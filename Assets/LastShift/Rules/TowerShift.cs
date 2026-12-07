using System;
using System.Collections.Generic;
using System.Linq;

namespace LastShift
{
    [Serializable] public sealed class TowerOption { public int Id; public string Label; }
    [Serializable] public sealed class TowerView
    {
        public int Floor;
        public string Job, Place, Services, Hint, Brief;
        public float Reveal;
        public string[] Orders;
        public TowerOption[] Options;
        public int[] VisibleVents, OpeningGrilles;
    }

    public static class TowerMap
    {
        public static readonly string[] Rooms={"Lobby","Maintenance","Security","Laundry","Guest Room 101","Guest Room 102","Housekeeping","Linen Store","Suite 201","Suite 202","Communications","Roof Plant"};
        public static string Level(int f)=>f<0?"Basement":f==0?"Ground":f==1?"First":"Second";
        public static float X(int room)=>room%2==0?-5:5;
        public static float Z(int room)=>room%4<2?4:-4;
        public static float VentX(int room)=>Math.Sign(X(room))*8.9f;
        public static float VentZ(int room)=>Math.Sign(Z(room))*5.95f;
        public static int Room(float x,float z)=>Math.Abs(z)<1.45f?-1:(z>0?0:2)+(x<0?0:1);
        public static string Place(int f,float x,float z)=>Level(f)+" · "+(f<0?(x>3?"Ritual chamber":x< -3?"Vent junction":"Service tunnel"):Room(x,z)<0?"Corridor":Rooms[f*4+Room(x,z)]);
        public static bool Walk(float x,float z,int floor=0)
        {
            if(floor<0)return Math.Abs(x)<=10 && Math.Abs(z)<= (Math.Abs(x)>=3 ? 4.5f : 1.3f);
            if(Math.Abs(x)>10 || Math.Abs(z)>6.8f)return false;
            if(Math.Abs(z)>1.25f && Math.Abs(x)<.22f)return false;
            return Math.Abs(Math.Abs(z)-1.5f)>.22f || Math.Abs(Math.Abs(x)-5)<1.05f;
        }
        public static bool Sees(float x,float z,float xx,float zz,float range,int floor=0)
        {
            float dx=xx-x,dz=zz-z;
            if(dx*dx+dz*dz>range*range)return false;
            for(int i=1;i<=32;i++)if(!Walk(x+dx*i/32,z+dz*i/32,floor))return false;
            return true;
        }
    }

    public sealed partial class MatchRules
    {
        private sealed class Order { public int Job,Step,Owner; public int[] Route; public bool Done=>Step==Route.Length; }
        private static readonly string[] Jobs={"Janitor","Laundry Attendant","Engineer","Housekeeper","Desk Clerk","Security Officer"};
        private static readonly string[][] Steps={
            new[]{"Sweep grille","Clear obstruction"},new[]{"Collect linen","Load washer","Deliver clean linen"},
            new[]{"Fetch fuse","Repair breaker"},new[]{"Service room","Return cart"},
            new[]{"Verify request","Route call"},new[]{"Test alarm","Inspect terminal"}};
        private static readonly int[][] Routes={new[]{4,1},new[]{7,3,5},new[]{6,11},new[]{8,6},new[]{0,10},new[]{9,2}};
        private static readonly int[] Alt={11,4,1,7,2,10}, Service={0,1,0,1,2,2};
        private readonly List<Order> _orders=new List<Order>();
        private readonly int[] _services=new int[3];
        private readonly List<int> _clueFloors=new List<int>();
        private Random _draw;
        private bool _tower,_pocketMove,_forged;
        private readonly List<string> _revisions=new List<string>();
        private int _anchor=-1;
        private double _reveal;

        private void InitializeTower(int seed)
        {
            _tower=true; _reveal=4; _draw=new Random(seed^0x7201);
            var deal=Enumerable.Range(0,6).OrderBy(i=>_draw.Next()).ToArray();
            for(int i=0;i<_players.Length;i++)
            {
                var p=_players[i]; p.Job=deal[i%6]; Place(p,-6+i%4*.65f,3+i/4*.7f);
            }
            DealOrders();
        }
        private void DealOrders()
        {
            _orders.Clear(); _forged=false;
            int target=_players.Length-2;
            var planned=(int[])_services.Clone();
            var uses=new int[Jobs.Length];
            for(int i=0;i<_players.Length+1;i++)
            {
                int service=Enumerable.Range(0,3).OrderBy(s=>planned[s]>=target)
                    .ThenBy(s=>planned[s]).ThenBy(s=>(s+_shift)%3).First();
                int job=Enumerable.Range(0,Jobs.Length).Where(j=>Service[j]==service)
                    .OrderBy(j=>uses[j]).ThenByDescending(j=>_players.Any(p=>p.Job==j))
                    .ThenBy(j=>_draw.Next()).First();
                _orders.Add(new Order{Job=job,Route=(int[])Routes[job].Clone()});
                uses[job]++;
                planned[service]++;
            }
            // Keep at least one route open for every service still offline at shift start.
            foreach(int service in Enumerable.Range(0,3).Where(s=>_services[s]<target && !_orders.Any(o=>Service[o.Job]==s)))
            {
                var spare=_orders.Last(o=>_orders.Count(other=>Service[other.Job]==Service[o.Job])>1);
                spare.Job=Array.FindIndex(Service,s=>s==service);
                spare.Route=(int[])Routes[spare.Job].Clone();
            }
        }
        private void ReleaseOrders(int id)
        {
            foreach(var o in _orders.Where(o=>!o.Done && o.Owner==id)){o.Owner=0;o.Step=0;}
        }
        private bool TowerAdjacent(Participant a,Participant b)
        {
            if(a.Floor!=b.Floor)return false;
            int x=TowerMap.Room(a.X,a.Z),y=TowerMap.Room(b.X,b.Z);
            return x!=y && (x<0 || y<0 || (x^y)==1 || (x^y)==2);
        }
        private void TowerMove(Participant p,float x,float z)
        {
            if(!TowerMap.Walk(x,z,p.Floor))return;
            if(p.Floor==0 && TowerMap.Room(x,z)==1 && TowerMap.Room(p.X,p.Z)!=1)
            {
                if(p.Restricted)return;
                Log("Ground Maintenance entry: "+(p.BadgeMasked?"Unreadable badge":p.Name));p.BadgeMasked=false;
            }
            p.X=x;p.Z=z;
        }
        private static bool Near(Participant p,float x,float z)=>TowerMap.Sees(p.X,p.Z,x,z,1.65f,p.Floor);
        private IEnumerable<TowerOption> Options(Participant p)
        {
            TowerOption O(int id,string label)=>new TowerOption{Id=id,Label=label};
            if(_phase!=MatchPhase.Work || _reveal>0)yield break;
            if(p.State==PlayerState.Pocketed)
            {
                if(!_pocketMove){yield return O(31,"Loosen seam");yield return O(32,"Kick clasp");} yield break;
            }
            if(p.State!=PlayerState.Active)yield break;
            if(p.Floor<0)
            {
                if(p==_carrier && DistractionActive && _victim?.State==PlayerState.Pocketed && Near(p,6,0))yield return O(33,"Deliver hostage");
                if(p.IsConspirator && (p!=_carrier || _victim?.State!=PlayerState.Pocketed || DistractionActive) && Near(p,-6,0))for(int r=0;r<12;r++)
                    if(!(p.Restricted && r==1))yield return O(100+r,"Exit · "+TowerMap.Rooms[r]);
                yield break;
            }
            if(Near(p,-9,0)||Near(p,9,0))
            {
                if(p.Floor<2)yield return O(1,"Stairs up");
                if(p.Floor>0)yield return O(2,"Stairs down");
            }
            for(int i=0;i<_belongings.Count;i++)if(_clueFloors[i]==p.Floor && !_belongings[i].Inspected && Near(p,_belongings[i].X,_belongings[i].Z))yield return O(1000+i,"Inspect belonging");
            for(int r=p.Floor*4;r<p.Floor*4+4;r++)
            {
                if(Near(p,TowerMap.VentX(r),TowerMap.VentZ(r)))
                {
                    if(p.IsConspirator && (!p.Restricted||r!=1) && (p!=_carrier || _victim?.State!=PlayerState.Pocketed || DistractionActive))yield return O(50+r,"Enter basement vent");
                    else yield return O(20,"Inspect grille");
                }
                bool atStation=Near(p,TowerMap.X(r),TowerMap.Z(r));
                bool atGrille=Near(p,TowerMap.VentX(r),TowerMap.VentZ(r));
                if(!atStation && !atGrille)continue;
                if(atStation && r==_anchor && _victim?.State==PlayerState.InLair && !DistractionActive && !p.IsConspirator)yield return O(34,"Break ritual anchor");
                if(atStation && r==2)yield return O(35,"Read security records");
                for(int i=0;i<_orders.Count;i++)
                {
                    var o=_orders[i]; if(o.Done)continue;
                    if((o.Job==0 && o.Step==0 ? atGrille : atStation) && o.Route[o.Step]==r && (o.Owner==0||o.Owner==p.Id))yield return O(200+i,Steps[o.Job][o.Step]+" #"+(i+1));
                    if(atStation && r==0 && p.IsConspirator && !_forged && o.Owner==0 && o.Step==0)yield return O(300+i,"Redirect #"+(i+1)+" to "+TowerMap.Rooms[Alt[o.Job]]);
                }
            }
        }
        private bool TowerInteract(Participant p,int id)
        {
            if(p.Pending!=0 || !Options(p).Any(o=>o.Id==id))return false;
            if(id>=1000){var b=_belongings[id-1000];b.Inspected=true;Log(b.OwnerName+" disappeared at "+b.Room+" ("+b.Time+")");return true;}
            if(id>=300){var o=_orders[id-300];int k=o.Route.Length-1;_revisions.Add(ClockText()+" · "+TowerMap.Level(o.Route[k]/4)+" / "+TowerMap.Rooms[o.Route[k]]+" → "+TowerMap.Level(Alt[o.Job]/4)+" / "+TowerMap.Rooms[Alt[o.Job]]);o.Route[k]=Alt[o.Job];_forged=true;return true;}
            if(id==31||id==32){_pocketMove=true;if(id==31){_pocketEndsAt-=5;if(_clock>=_pocketEndsAt)Escape();}else foreach(var q in _players.Where(q=>q.State==PlayerState.Active && q.Floor==_carrier.Floor && (TowerAdjacent(q,_carrier)||TowerMap.Room(q.X,q.Z)==TowerMap.Room(_carrier.X,_carrier.Z))))q.ShrinkCueSequence++;return true;}
            if(id==1||id==2){p.Floor+=id==1?1:-1;Place(p,p.X,p.Z);return true;}
            if(id==20){Log(p.Name+" inspected a grille at "+TowerMap.Place(p.Floor,p.X,p.Z));return true;}
            if(id==35){foreach(var revision in _revisions)Log("Dispatch revision "+revision);if(_victim?.State==PlayerState.InLair && _belongings.Last().Inspected)Log("Anchor traced to "+TowerMap.Level(_anchor/4)+" · "+TowerMap.Rooms[_anchor]);return true;}
            if(id==33){if(_clock>=_pocketEndsAt-ClockEpsilon)return false;_victim.State=PlayerState.InLair;_victim.Floor=-1;Place(_victim,6,0);_pocketEndsAt=0;_anchor=_draw.Next(12);return true;}
            double duration=2;
            if(id==34)duration=4;
            if(id>=200){var o=_orders[id-200];o.Owner=p.Id;duration=p.Job==o.Job?2:4;}
            p.Speed=p.InputX=p.InputZ=0;p.Pending=id;p.Due=_clock+duration;return true;
        }
        private void ResolveTowerActions()
        {
            foreach(var p in _players)
            {
                int id=p.Pending;if(id==0||p.Due>_clock+ClockEpsilon)continue;
                p.Pending=0;if(!Options(p).Any(o=>o.Id==id))continue;
                if(id>=200){var o=_orders[id-200];o.Step++;if(o.Done){_services[Service[o.Job]]++;_completedJobs++;Log(p.Name+" completed #"+(id-199)+" at "+TowerMap.Place(p.Floor,p.X,p.Z));}}
                else if(id>=100){int r=id-100;p.Floor=r/4;Place(p,TowerMap.VentX(r),TowerMap.VentZ(r));}
                else if(id>=50){p.LastVent=id-50;p.Floor=-1;Place(p,-6,0);}
                else if(id==34){var v=_victim;ClearCapture();v.State=PlayerState.Active;v.Floor=p.Floor;Place(v,p.X,p.Z);v.CanBeCapturedAt=_clock+10;_anchor=-1;Log(p.Name+" broke the anchor.");}
            }
        }
        private void FillTower(MatchSnapshot s,Participant p)
        {
            int goal=_players.Length-2;
            var assignment=_orders.FirstOrDefault(o=>!o.Done && o.Job==p.Job) ?? _orders.FirstOrDefault(o=>!o.Done);
            string brief=assignment==null?"Review the service board.":Steps[assignment.Job][assignment.Step]+" at "+TowerMap.Level(assignment.Route[assignment.Step]/4)+" / "+TowerMap.Rooms[assignment.Route[assignment.Step]]+".";
            s.Tower=new TowerView{Floor=p.Floor,Job=Jobs[p.Job],Place=TowerMap.Place(p.Floor,p.X,p.Z),Reveal=(float)_reveal,
                Brief=brief,
                Services=string.Join(" · ",new[]{"Power","Safety","Comms"}.Select((n,i)=>n+" "+Math.Min(goal,_services[i])+"/"+goal)),
                Hint=p.Pending!=0?(p.Pending>=50 && p.Pending<200?"Travelling through vent… ":"Working… ")+Math.Ceiling(p.Due-_clock)+"s":p.IsConspirator && p.Floor>=0?"Find the grille in the outer corner of any room.":p.Floor<0?"Choose an exit at the vent junction, or head to the ritual chamber.":"Check work orders for your next station.",
                Orders=_orders.Select((o,i)=>"#"+(i+1)+" "+Jobs[o.Job]+" · "+(o.Done?"Complete":Steps[o.Job][o.Step]+" · "+TowerMap.Level(o.Route[o.Step]/4)+" / "+TowerMap.Rooms[o.Route[o.Step]])).ToArray(),
                Options=p.Pending==0?Options(p).ToArray():Array.Empty<TowerOption>(),
                OpeningGrilles=_players.Where(q=>q.Pending>=100 && q.Pending<112).Select(q=>q.Pending-100).Where(r=>r/4==p.Floor && p.State==PlayerState.Active && TowerMap.Sees(p.X,p.Z,TowerMap.VentX(r),TowerMap.VentZ(r),7.5f)).Distinct().ToArray(),
                VisibleVents=_players.Where(q=>q.Floor==p.Floor && q.Pending>=50&&q.Pending<200 && TowerMap.Sees(p.X,p.Z,q.X,q.Z,7.5f,p.Floor) && p.State!=PlayerState.Pocketed).Select(q=>q.Id).ToArray()};
            foreach(var v in s.Players){var q=_byId[v.Id];v.Visible=p.State!=PlayerState.Pocketed&&q.State!=PlayerState.Pocketed&&p.Floor==q.Floor&&TowerMap.Sees(p.X,p.Z,q.X,q.Z,7.5f,p.Floor);
                v.Uniform=v.Visible||p==q?q.Job+1:0;
                v.X=v.Visible?q.X:0;v.Z=v.Visible?q.Z:0;v.State=v.Visible||p==q?q.State:PlayerState.Missing;}
            s.RitualProgress=p.Floor<0 || p.IsConspirator?(float)(_ritualElapsed/_settings.RitualSeconds):0;
            s.Stations=Array.Empty<StationView>();s.Belongings=_belongings.Where((b,i)=>_clueFloors[i]==p.Floor && p.State!=PlayerState.Pocketed && TowerMap.Sees(p.X,p.Z,b.X,b.Z,7.5f)).Select(ViewBelonging).ToArray();
            s.ShiftJobsTotal=_orders.Count;s.ShiftJobsCompleted=_orders.Count(o=>o.Done);
        }
    }
}

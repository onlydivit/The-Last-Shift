using System;
using System.Linq;
using LastShift;

internal static class TowerTests
{
    static MatchRules game;
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static MatchSnapshot View(int id)=>game.SnapshotFor(id);
    static PlayerView Me(int id)=>View(id).Players.Single(p=>p.Id==id);
    static bool Use(int id,int target)=>game.Apply(id,new MatchAction(ActionKind.Interact,target));
    static void Walk(int id,float x,float z)
    {
        for(int i=0;i<400;i++)
        {
            var p=Me(id);float dx=x-p.X,dz=z-p.Z;
            if(dx*dx+dz*dz<.014f){game.SetMovement(id,0,0);return;}
            game.SetMovement(id,dx*10,dz*10);game.Tick(.027f);
        }
        throw new Exception("Unreachable "+x+","+z);
    }
    static void Go(int id,int room,bool grille=false)
    {
        var p=Me(id);
        if(Math.Abs(p.Z)>1){float door=p.X<0?-5:5;Walk(id,door,p.Z);Walk(id,door,0);}
        while(View(id).Tower.Floor!=room/4){Walk(id,-9,0);Check(Use(id,View(id).Tower.Floor<room/4?1:2),"stairs");}
        Walk(id,TowerMap.X(room),0);Walk(id,TowerMap.X(room),TowerMap.Z(room));
        if(grille)Walk(id,TowerMap.VentX(room),TowerMap.VentZ(room));
    }
    static void New(int count,int seed=7)
    {
        game=new MatchRules(Enumerable.Range(1,count).Select(n=>new PlayerSeat(n,"P"+n)).ToArray(),seed,new MatchSettings{FourLevels=true,WorkSeconds=1800,FixedConspiratorIds=count>=7?new[]{1,7}:new[]{1}});
    }
    public static void Run()
    {
        foreach(int n in new[]{4,6,7,8})
        {
            New(n);Check(Enumerable.Range(1,n).Select(id=>View(id).Tower.Job).Distinct().Count()==Math.Min(6,n),"job deal");
            game.Tick(3.99f);Check(!game.Apply(1,new MatchAction(ActionKind.Capture,2)),"reveal");
            game.Tick(.01f);Check(View(1).PhaseRemaining>1799.99f,"work clock");game.Tick(.01f);
            Check(View(1).Tower.Orders.Length==n+1,"orders");
        }
        New(4);game.Tick(4);
        for(int room=0;room<12;room++){Go(2,room,true);Check(!Use(2,50+room),"staff vent");
            Go(1,room,true); Check(Use(1,50+room),"corner grille entry");
            game.SetMovement(1,1,0);game.Tick(2.05f);
            Check(View(1).Tower.Floor==-1 && Use(1,100+room),"junction exit with held input");
            game.Tick(2.05f);Check(View(1).Tower.Floor==room/4 && Math.Abs(Me(1).X-TowerMap.VentX(room))<.1f,"arrive at corner");}
        Go(2,0);Go(1,0);Check(Use(1,300),"forge");Check(!Use(1,301),"shared forge limit");
        Check(game.Apply(1,new MatchAction(ActionKind.Capture,2)),"capture");
        Check(Use(2,32)&&!Use(2,31),"single pocket move");Go(1,0,true);
        Check(!Use(1,50),"emergency required");
        Check(game.Apply(1,new MatchAction(ActionKind.Distraction)) && Use(1,50),"carrier vent");
        game.Tick(2.1f);Check(View(1).Tower.Floor==-1&&!View(3).Players.Single(p=>p.Id==1).Visible,"floor privacy");
        Walk(1,6,0);Check(Use(1,33),"delivery");game.Apply(2,new MatchAction(ActionKind.Distress,0));
        Go(3,0);Check(Use(3,1000),"evidence");Go(3,2);Check(Use(3,35),"security");
        string trace=View(3).Evidence.Last();int anchor=Array.FindIndex(TowerMap.Rooms,r=>trace.EndsWith(" · "+r));
        Check(anchor>=0,"anchor trace");Go(3,anchor);game.Tick(25);
        Check(Use(3,34),"break anchor");game.Tick(4.1f);Check(Me(2).State==PlayerState.Active,"rescue");
        VerifyVentWitnessesAndAudit();
        VerifyServicesAndDeadlines();
        Console.WriteLine("PASS four-level staffing, vents, timed orders, forgery, escape, rescue and dawn outcomes");
    }

    static void VerifyVentWitnessesAndAudit()
    {
        New(8);game.Tick(4);
        Go(2,0,true);Go(1,0,true);Go(7,0,true);
        Go(4,4,true);
        Check(!View(4).Players.Single(p=>p.Id==2).Visible,"stacked room sight");
        int aboveCue=View(4).ShrinkCueSequence;
        Check(game.Apply(1,new MatchAction(ActionKind.Capture,2)) &&
            !game.Apply(7,new MatchAction(ActionKind.Capture,3)),"one hostage across both conspirators");
        int witnessCue=View(7).ShrinkCueSequence;
        Check(Use(2,32) && View(7).ShrinkCueSequence==witnessCue+1 && View(4).ShrinkCueSequence==aboveCue,"clasp audible on carrier floor only");
        Check(game.Apply(1,new MatchAction(ActionKind.Distraction)) && Use(1,50),"start vent");
        game.Tick(1.9f);
        Check(View(7).Tower.VisibleVents.Contains(1) && View(1).Tower.Floor==0,"visible entry duration");
        game.Tick(.11f);Walk(1,6,0);Check(Use(1,33),"ritual delivery");
        Walk(1,-6,0);Check(Use(1,100),"vent return");
        Check(View(7).Tower.OpeningGrilles.Contains(0) && !View(4).Tower.OpeningGrilles.Contains(0),"witness emerging grille");
        game.Tick(2.1f);Check(View(1).Tower.Floor==0,"emerge");
        game.Tick(80);Check(View(1).Outcome==MatchOutcome.Conspirators,"ritual victory");

        var seats=Enumerable.Range(1,4).Select(i=>new PlayerSeat(i,"Guest"+i)).ToArray();
        game=new MatchRules(seats,2,new MatchSettings{FourLevels=true,WorkSeconds=70,FixedConspiratorIds=new[]{1}});
        game.Tick(4);Go(1,0,true);Go(2,0,true);
        Check(game.Apply(1,new MatchAction(ActionKind.Capture,2)) && game.Apply(1,new MatchAction(ActionKind.Distraction)) && Use(1,50),"audit fixture");
        game.Tick(2.1f);Walk(1,6,0);Check(Use(1,33),"deliver before audit");
        game.Tick(View(1).PhaseRemaining+.01f);
        float progress=View(1).RitualProgress;
        game.Tick(10);
        Check(View(1).Phase==MatchPhase.Audit && progress>0 && progress==View(1).RitualProgress && View(1).DistractionRemaining==0,"audit holds ritual");
    }
    static void VerifyServicesAndDeadlines()
    {
        foreach(int n in new[]{4,6,7,8})
        {
            var draws=new System.Collections.Generic.HashSet<string>();
            for(int seed=0;seed<8;seed++)
            {
                game=new MatchRules(Enumerable.Range(1,n).Select(i=>new PlayerSeat(i,"Guest"+i)).ToArray(),seed,new MatchSettings{FourLevels=true});
                var roles=Enumerable.Range(1,n).Where(i=>View(i).AmConspirator).ToArray();
                Check(roles.Length==(n<7?1:2),"allegiance count");
                draws.Add(string.Join(",",roles));
            }
            Check(draws.Count>1,"fresh role draw");
        }

        New(4);game.Tick(4);
        Check(game.Apply(1,new MatchAction(ActionKind.Capture,2)) && Use(2,31),"loosen seam");
        Check(View(2).PocketRemaining<=40.01f,"shortened deadline");
        Go(1,0,true);
        game.Tick(View(2).PocketRemaining-12);
        Check(game.Apply(1,new MatchAction(ActionKind.Distraction)) && Use(1,50),"enter before deadline");
        game.Tick(2.1f);Walk(1,6,0);game.Tick(View(2).PocketRemaining);
        Check(!Use(1,33) && Me(2).State==PlayerState.Active && View(2).Tower.Floor==0,"underground deadline escape");
        game.Tick(6000);
        Check(View(3).Outcome==MatchOutcome.Conspirators,"offline service at dawn");

        New(4);game.Tick(4);
        bool raced=false, specialist=false, assisted=false;
        for(int shift=1;shift<=3;shift++)
        {
            int count=View(3).Tower.Orders.Length;
            for(int i=0;i<count;i++)
            {
                string order=View(3).Tower.Orders[i];
                int worker=Enumerable.Range(1,4).FirstOrDefault(id=>order.Contains(View(id).Tower.Job));
                if(worker==0 || (specialist && !assisted))worker=Enumerable.Range(1,4).First(id=>!order.Contains(View(id).Tower.Job));
                bool skilled=order.Contains(View(worker).Tower.Job);
                while(!order.EndsWith("Complete"))
                {
                    string destination=order.Substring(order.LastIndexOf(" / ",StringComparison.Ordinal)+3);
                    int room=Array.IndexOf(TowerMap.Rooms,destination);
                    Go(worker,room,order.Contains("Sweep grille"));
                    int peer=worker==1?2:1;
                    if(!raced)Go(peer,room,order.Contains("Sweep grille"));
                    Check(Use(worker,200+i),"start station step");
                    if(!raced){Check(!Use(peer,200+i),"simultaneous claim denied");raced=true;}
                    game.Tick(skilled?1.95f:3.95f);
                    Check(View(worker).Tower.Orders[i]==order,"station time");
                    game.Tick(.06f);
                    string next=View(worker).Tower.Orders[i];
                    Check(next!=order,"station result");order=next;
                }
                specialist|=skilled;assisted|=!skilled;
            }
            game.Tick(View(3).PhaseRemaining+.01f);
            game.Tick(View(3).PhaseRemaining+.01f);
        }
        Check(specialist&&assisted&&View(3).Outcome==MatchOutcome.Employees,"restored services at dawn");
    }
}

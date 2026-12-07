using UnityEngine;

namespace LastShift
{
    public sealed partial class HotelView
    {
        [System.Serializable] private class Shell { public Deck[] floors; }
        [System.Serializable] private class Deck { public Solid[] blocks; public Sign[] labels; }
        [System.Serializable] private class Sign { public string n; public float x,z; }
        [System.Serializable] private class Solid : Sign { public float y,w,h,d; public string c; }
        private Transform[] decks;
        private GameObject[] openingGrilles;

        private void DressBasement(Transform root)
        {
            // Wall-mounted fittings leave the central passage and both interaction points clear.
            for (int line = 0; line < 2; line++)
            {
                float height = .54f + line * .37f;
                Block(root, "Copper supply pipe", new Vector3(-6.5f, height, 4.28f),
                    new Vector3(6.6f, .12f, .12f), HotelGold);
                for (int clamp = -2; clamp <= 2; clamp++)
                    Block(root, "Pipe coupling", new Vector3(-6.5f + clamp * 1.3f, height, 4.28f),
                        new Vector3(.095f, .18f, .18f), Steel);
            }
            var valve = Group("Shutoff wheel", root, new Vector3(-7.5f, .94f, 4.03f));
            valve.localRotation = Quaternion.Euler(90, 0, 0);
            Ring(valve, "Wheel rim", Vector3.zero, .29f, .045f, HotelGold, 12);
            for (int spoke = 0; spoke < 3; spoke++)
                Block(valve, "Wheel spoke", Vector3.zero, new Vector3(.55f, .04f, .035f),
                    HotelGold).transform.localRotation = Quaternion.Euler(0, spoke * 60, 0);

            for (int x = -4; x <= 4; x += 2)
                for (int side = -1; side <= 1; side += 2)
                    Block(root, "Inlaid arrow", new Vector3(x, .051f, side * .15f),
                        new Vector3(.48f, .012f, .065f), HotelGold, true).transform.localRotation =
                        Quaternion.Euler(0, side * 40, 0);

            var seal = new Vector3(6, .068f, 0);
            Ring(root, "Outer seal", seal, 1.2f, .06f, Violet, 32);
            Ring(root, "Inner seal", seal, .85f, .035f, Paper, 6);
            for (int i = 0; i < 6; i++)
            {
                var rotation = Quaternion.Euler(0, i * 60, 0);
                var mark = seal + rotation * Vector3.forward * 1.04f;
                Block(root, "Seal mark", mark, new Vector3(.045f, .02f, .18f), Violet, true)
                    .transform.localRotation = rotation;
            }
            foreach (float x in new[] {-8.5f, -4f, 4f, 8.5f})
            {
                var lamp = new Vector3(x, 1.13f, 4.18f);
                Block(root, "Lamp backplate", lamp, new Vector3(.40f, .66f, .12f), Steel);
                Ellipsoid(root, "Wall light", lamp + Vector3.back * .12f,
                    new Vector3(.25f, .42f, .22f), x < 0 ? LampCream : Violet, true);
            }
        }

        private void ShowDeck(int floor,bool seeing)
        {
            if(decks==null)
            {
                decks=new Transform[4];
                openingGrilles=new GameObject[12];
                var data=JsonUtility.FromJson<Shell>(Resources.Load<TextAsset>("FourLevelHotel").text);
                for(int i=0;i<4;i++)
                {
                    var root=Group(TowerMap.Level(i-1),_world,Vector3.up*(i-1)*4);
                    decks[i]=root;
                    foreach(var b in data.floors[i].blocks)
                    {
                        ColorUtility.TryParseHtmlString("#"+b.c,out var color);
                        Block(root,b.n,new Vector3(b.x,b.y,b.z),new Vector3(b.w,b.h,b.d),color);
                    }
                    if(i>0)for(int room=(i-1)*4;room<i*4;room++)
                    {
                        var center=new Vector3(TowerMap.VentX(room),.045f,TowerMap.VentZ(room));
                        Block(root,"Grille frame",center,new Vector3(1.28f,.08f,1.02f),HotelGold);
                        Block(root,"Vent throat",center+Vector3.up*.055f,new Vector3(1.15f,.06f,.90f),new Color(.09f,.13f,.14f));
                        for(int blade=-3;blade<=3;blade++)
                            Block(root,"Grille slat",center+new Vector3(0,.11f,blade*.12f),new Vector3(1.09f,.06f,.065f),Paper);
                    }
                    if (i == 0) DressBasement(root);
                    MergeBlocks(root);
                    if(i>0)for(int r=(i-1)*4;r<i*4;r++){
                        var sign=Label(root,"Grille opening…",new Vector3(TowerMap.VentX(r),.8f,TowerMap.VentZ(r)),Paper,.13f);
                        openingGrilles[r]=sign.gameObject;
                    }
                    foreach(var s in data.floors[i].labels) Label(root,s.n,new Vector3(s.x,1.18f,s.z),Paper,.13f);
                }
            }
            for(int r=0;r<12;r++)
                openingGrilles[r].SetActive(System.Array.IndexOf(_lastSnapshot.Tower.OpeningGrilles,r)>=0);
            _hotel.gameObject.SetActive(false); _lair.gameObject.SetActive(false);
            for(int i=0;i<4;i++) decks[i].gameObject.SetActive(seeing && i==floor+1);
        }
    }
}

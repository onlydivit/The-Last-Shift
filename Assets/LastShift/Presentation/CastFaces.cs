using UnityEngine;

namespace LastShift
{
    public sealed partial class HotelView
    {
        private static void SculptFace(CharacterSurface m, Outfit o)
        {
            bool older=o.Style==Look.Bomber, round=o.Style==Look.Raglan, fine=o.Style==Look.Pullover||o.Style==Look.Cardigan;
            float w=older?.157f:round?.153f:fine?.128f:.141f;
            float jaw=older?.89f:round?.78f:fine?.67f:.72f;
            Color skin=o.Skin, blush=Color.Lerp(skin,new Color(.76f,.34f,.26f),.23f);
            m.Loft(skin,S(-.030f,.045f,.056f,.017f),S(-.014f,w*.57f,.085f,.020f),S(.024f,w*jaw,.109f,.015f),
                S(.072f,w*.92f,.118f,.010f),S(.113f,w,.124f,.007f),S(.146f,w*.99f,.119f,.001f),
                S(.183f,w*.985f,.122f,.002f),S(.216f,w,.129f),S(.254f,w*.95f,.123f,-.003f),
                S(.292f,w*.83f,.111f,-.008f),S(.321f,w*.55f,.080f,-.012f),S(.333f,.025f,.043f,-.016f));
            float eyeX=w*.46f, eyeY=.156f;
            Color lash=Shade(o.Hair,.55f);
            for(int s=-1;s<=1;s+=2)
            {
                var ear=new Vector3(s*w*.991f,.122f,-.005f);
                m.Oval(skin,ear,new Vector3(.028f,.044f,.025f),s*-9);
                m.Oval(blush,ear+new Vector3(s*.016f,-.001f,.014f),new Vector3(.012f,.025f,.013f));
                float x=s*eyeX, rise=(s<0?.004f:0);
                m.Oval(new Color(.92f,.86f,.74f),new Vector3(x,eyeY,.108f),new Vector3(.038f,.026f,.022f),s*4);
                var iris=older||round?new Color(.36f,.23f,.12f):new Color(.23f,.29f,.24f);
                m.Oval(iris,new Vector3(x-.003f,eyeY,.129f),new Vector3(.016f,.020f,.005f));
                m.Oval(lash,new Vector3(x-.003f,eyeY,.133f),new Vector3(.008f,.015f,.003f));
                m.Oval(Color.white,new Vector3(x-.007f,eyeY+.009f,.136f),new Vector3(.004f,.004f,.002f));
                m.Strand(lash,.65f,K(x-s*.034f,eyeY-.003f,.126f,.0015f),K(x-s*.012f,eyeY+.020f,.127f,.004f),
                    K(x+s*.014f,eyeY+.021f,.120f,.004f),K(x+s*.035f,eyeY+.002f,.106f,.002f));
                m.Strand(blush,.65f,K(x-s*.034f,eyeY-.002f,.126f,.002f),K(x,eyeY-.020f,.122f,.003f),
                    K(x+s*.034f,eyeY+.001f,.106f,.002f));
                m.Strand(o.Hair,.65f,K(s*(eyeX-.034f),.184f+rise,.128f,.006f),K(s*(eyeX-.017f),.191f+rise,.125f,older?.013f:.009f),
                    K(s*(eyeX+.010f),.195f+rise,.116f,older?.012f:.008f),K(s*(eyeX+.039f),.181f+rise,.094f,.002f));
            }
            float nose=fine?.038f:older?.049f:.042f;
            m.Loft(skin,S(.095f,.009f,.011f,.131f),S(.103f,nose*.57f,.024f,.139f),
                S(.113f,nose*.75f,.030f,.145f),S(.126f,nose*.59f,.029f,.138f),
                S(.161f,.015f,.020f,.120f),S(.183f,.012f,.012f,.113f));
            for(int s=-1;s<=1;s+=2)
            {
                m.Oval(blush,new Vector3(s*nose*.70f,.103f,.148f),new Vector3(.014f,.010f,.014f));
                m.Oval(Shade(blush,.58f),new Vector3(s*nose*.67f,.098f,.159f),new Vector3(.008f,.0037f,.004f));
            }
            Color lip=Color.Lerp(skin,new Color(.62f,.26f,.21f),.57f);
            float mouth=older?.060f:.047f;
            m.Strand(lip,.88f,K(-mouth,.057f,.115f,.002f),K(-.020f,.064f,.133f,.006f),K(0,.061f,.137f,.005f),
                K(.019f,.064f,.132f,.006f),K(mouth,.060f,.115f,.002f));
            m.Strand(Color.Lerp(lip,skin,.30f),.85f,K(-mouth,.055f,.116f,.001f),K(0,.051f,.134f,.007f),K(mouth,.058f,.116f,.002f));
            if (older) Beard(m,o,w);
            if (round)
                for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<6;i++)
                    {
                        float x=.056f+.009f*i;
                        float z=.008f+.124f*Mathf.Sqrt(1-x*x/(w*w));
                        m.Oval(Shade(blush,.71f),new Vector3(s*x,.116f+.006f*Mathf.Sin(i*2),z+.001f),
                            new Vector3(.0025f,.0021f,.0025f));
                    }
            if(o.Style==Look.Pullover) Spectacles(m,eyeX,eyeY,w);
            StyleHair(m,o,w);
        }

        private static void Beard(CharacterSurface m,Outfit o,float w)
        {
            Color beard=Color.Lerp(o.Hair,new Color(.59f,.54f,.49f),.62f);
            m.Loft(beard,S(-.039f,.042f,.056f,.023f),S(-.023f,.096f,.089f,.020f),
                S(.003f,w*.87f,.109f,.016f),S(.035f,w*.92f,.116f,.013f),S(.044f,w*.91f,.111f,.013f));
            for(int s=-1;s<=1;s+=2)
            {
                m.Strand(beard,.72f,K(s*w*.95f,.160f,.015f,.015f),K(s*w*.91f,.104f,.049f,.027f),
                    K(s*w*.82f,.065f,.081f,.032f),K(s*.080f,.038f,.112f,.034f),K(s*.030f,.018f,.121f,.023f));
                m.Strand(Shade(beard,.82f),.70f,K(s*.001f,.079f,.145f,.006f),K(s*.021f,.080f,.149f,.013f),
                    K(s*.044f,.072f,.141f,.012f),K(s*.066f,.057f,.122f,.005f));
                for(int i=0;i<7;i++)
                {
                    float x=s*(.015f+i*.014f);
                    float z=.018f+.108f*Mathf.Sqrt(1-Mathf.Pow(x/(w*.9f),2));
                    m.Strand(Shade(beard,1.14f),.5f,K(x,.026f,z,.001f),K(x-s*.002f,.013f,z+.001f,.002f),
                        K(x-s*.006f,.004f,z-.001f,.001f));
                }
            }
        }

        private static void Spectacles(CharacterSurface m,float x,float y,float w)
        {
            Color frame=new Color(.23f,.16f,.112f);
            for(int s=-1;s<=1;s+=2)
            {
                var loop=new Vector4[17];
                for(int i=0;i<loop.Length;i++)
                {
                    float a=i*Mathf.PI/8;
                    loop[i]=K(s*x+.046f*Mathf.Cos(a),y+.039f*Mathf.Sin(a),.144f-s*.009f*Mathf.Cos(a),.004f);
                }
                m.Strand(frame,1,loop);
                m.Strand(frame,1,K(s*(x+.045f),y+.005f,.134f,.004f),K(s*w,y+.013f,.062f,.0035f),
                    K(s*(w+.010f),y+.014f,-.006f,.004f));
            }
            m.Strand(frame,1,K(-x+.044f,y+.003f,.153f,.004f),K(0,y+.010f,.157f,.004f),K(x-.044f,y+.003f,.153f,.004f));
        }

        private static void StyleHair(CharacterSurface m,Outfit o,float w)
        {
            bool scarf=o.Style==Look.Scarf, cap=o.Style==Look.Stripes;
            var color=scarf||cap?o.Accent:o.Hair;
            float lift=scarf||cap?.015f:.009f;
            m.HairCap(color,w,lift);
            if(scarf)
            {
                m.Loft(color,S(-.123f,.104f,.078f,-.004f),S(-.087f,.121f,.097f,-.004f),
                    S(-.047f,.094f,.081f),S(-.008f,.089f,.068f,-.016f));
                for(int s=-1;s<=1;s+=2)
                    m.Strand(color,.9f,K(s*(w-.012f),.204f,.056f,.031f),K(s*w,.12f,.035f,.044f),
                        K(s*(w-.02f),.042f,.044f,.043f),K(s*.078f,-.042f,.061f,.044f),K(s*.029f,-.089f,.069f,.020f));
                return;
            }
            if(cap)
            {
                m.Loft(color,S(.210f,w+.009f,.137f,-.004f),S(.224f,w+.020f,.149f,-.007f),
                    S(.253f,w+.018f,.149f,-.008f),S(.26f,w+.004f,.140f,-.010f),S(.301f,w*.98f,.13f,-.012f),
                    S(.351f,w*.76f,.102f,-.019f),S(.37f,.047f,.055f,-.025f),S(.374f,.012f,.015f,-.025f));
                return;
            }
            bool curls=o.Style==Look.Raglan || o.Style==Look.Denim;
            if(o.Style==Look.Raglan)
            {
                // Layer short wavy locks over the crown and temples, with an uneven fringe.
                for(int row=0;row<3;row++)
                {
                    int count=7+row*5;
                    for(int i=0;i<count;i++)
                    {
                        float a=(i+.48f*row)*360/count, noise=Mathf.Sin(i*3.7f+row);
                        float end=(.49f+.255f*row)*CharacterSurface.Hairline(a)+.08f*noise;
                        var tuft=new Vector4[5];
                        for(int j=0;j<5;j++)
                        {
                            float t=j/4f;
                            Vector3 p=CharacterSurface.HairPoint(a+17*Mathf.Sin(t*4+noise),
                                end-.47f+.50f*t,w,.011f+.014f*Mathf.Sin(t*Mathf.PI));
                            tuft[j]=K(p.x,p.y,p.z,.003f+.018f*Mathf.Sin(Mathf.PI*t));
                        }
                        m.Strand(Shade(o.Hair,.70f+.13f*(1+noise)),.72f,tuft);
                    }
                }
                return;
            }
            for(int i=0;i<27;i++)
            {
                float angle=-180+i*360f/27, line=CharacterSurface.Hairline(angle);
                float variation=Mathf.Sin(i*2.41f);
                bool partLeft=o.Style==Look.Cardigan || o.Style==Look.Pullover;
                float sweep=partLeft?(angle< -23?-35:75):curls?23:46;
                var lockPath=new Vector4[6];
                for(int j=0;j<6;j++)
                {
                    float t=j/5f;
                    float a=angle+(1-t)*sweep+(curls?8*Mathf.Sin(t*5+i):0);
                    float front=Mathf.Max(0,Mathf.Cos(angle*Mathf.Deg2Rad));
                    float polar=Mathf.Lerp(.20f,line+(curls?.13f+.14f*variation:.055f*variation)
                        -.18f*front,t);
                    float volume=lift+.008f*Mathf.Sin(Mathf.PI*t)+(curls?.008f*(1+variation):.001f);
                    var pos=CharacterSurface.HairPoint(a,polar,w,volume);
                    float width=(curls?.022f:.014f)*Mathf.Sin(Mathf.PI*t)+.002f;
                    lockPath[j]=K(pos.x,pos.y,pos.z,width);
                }
                Color strand=Shade(o.Hair,.94f+.13f*(1+variation));
                if(o.Style==Look.Bomber && Mathf.Abs(angle)>55)
                    strand=Color.Lerp(strand,new Color(.58f,.52f,.47f),.23f+.13f*variation);
                m.Strand(strand,.52f,lockPath);
            }
            if(o.Style==Look.Cardigan)
            {
                for(int i=0;i<8;i++)
                {
                    float t=i/7f;
                    m.Oval(Shade(o.Hair,1+.10f*(i%2)),new Vector3(.106f+.047f*Mathf.Sin(t*Mathf.PI),.082f-.266f*t,-.098f+.233f*t),
                        new Vector3(.041f-.019f*t,.054f-.022f*t,.043f-.019f*t),i%2==0?28:-25);
                }
                m.Oval(o.Accent,new Vector3(.11f,-.188f,.137f),new Vector3(.022f,.011f,.022f));
            }
            if(o.Style==Look.Denim)
                for(int i=0;i<12;i++)
                {
                    float a=i*2.4f, r=.073f*Mathf.Sqrt(i/12f);
                    m.Oval(Shade(o.Hair,.92f+.08f*(i%3)),new Vector3(r*Mathf.Sin(a),.333f+.05f*Mathf.Sin(i*1.7f),-.071f+r*Mathf.Cos(a)),
                        new Vector3(.055f,.066f,.058f));
                }
        }
    }
}

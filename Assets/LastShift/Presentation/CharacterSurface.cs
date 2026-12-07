using System.Collections.Generic;
using UnityEngine;

namespace LastShift
{
    // Builds smooth closed cross-sections, open cloth panels and swept strands in one mesh per body part.
    internal sealed class CharacterSurface
    {
        internal readonly struct Section
        {
            public readonly Vector3 Center;
            public readonly Vector2 Radius;
            public Section(float y, float width, float depth, float z = 0, float x = 0)
            {
                Center = new Vector3(x, y, z);
                Radius = new Vector2(width, depth);
            }
        }

        private readonly List<Vector3> points = new();
        private readonly List<Color32> colors = new();
        private readonly List<int> indices = new();

        public void Loft(Color dye, params Section[] sections) => Panel(dye, 0, 360, sections);

        public void Panel(Color dye, float startAngle, float endAngle, params Section[] sections)
        {
            const int around = 32;
            bool closed = endAngle - startAngle >= 360;
            int columns = closed ? around : around + 1;
            int first = points.Count;
            for (int i = 0; i <= (sections.Length-1)*3; i++)
            {
                int k = Mathf.Min(i/3, sections.Length-2);
                float t = i/3f-k;
                var a = sections[Mathf.Max(0,k-1)];
                var b = sections[k];
                var c = sections[k+1];
                var d = sections[Mathf.Min(k+2, sections.Length-1)];
                Vector3 center = Curve(a.Center,b.Center,c.Center,d.Center,t);
                Vector3 radius = Curve(a.Radius,b.Radius,c.Radius,d.Radius,t);
                for (int j = 0; j < columns; j++)
                {
                    float theta = Mathf.Lerp(startAngle,endAngle,j/(float)around)*Mathf.Deg2Rad;
                    Vertex(center + new Vector3(Mathf.Sin(theta)*Mathf.Max(.0001f,radius.x),0,
                        Mathf.Cos(theta)*Mathf.Max(.0001f,radius.y)), dye);
                }
                if (i > 0) Stitch(first+(i-1)*columns, columns, closed);
            }
            if (closed)
            {
                Cap(first, columns, sections[0].Center, dye, false);
                Cap(first+(sections.Length-1)*3*columns, columns, sections[sections.Length-1].Center, dye, true);
            }
        }

        public static Vector3 HairPoint(float azimuth, float polar, float width, float lift)
        {
            float a=azimuth*Mathf.Deg2Rad;
            return new Vector3((width+.005f+lift)*Mathf.Sin(polar)*Mathf.Sin(a),
                .18f+(.168f+lift)*Mathf.Cos(polar), -.005f+(.157f+lift)*Mathf.Sin(polar)*Mathf.Cos(a));
        }

        public static float Hairline(float angle)
        {
            float cos=Mathf.Cos(angle*Mathf.Deg2Rad);
            return 2.09f-.64f*cos+.10f*Mathf.Sin(2*angle*Mathf.Deg2Rad);
        }

        public void HairCap(Color dye,float width,float lift)
        {
            const int sides=48;
            int start=points.Count;
            for(int row=0;row<=12;row++)
            {
                for(int j=0;j<sides;j++)
                {
                    float a=j*360f/sides;
                    float phi=Mathf.Lerp(Hairline(a),.005f,row/12f);
                    Vertex(HairPoint(a,phi,width,lift),dye);
                }
                if(row>0) Stitch(start+(row-1)*sides,sides,true);
            }
        }

        public void Oval(Color dye, Vector3 center, Vector3 radii, float roll = 0)
        {
            const int around = 20, rows = 12;
            int first = points.Count;
            Quaternion tilt = Quaternion.Euler(0,0,roll);
            for (int i=0; i<=rows; i++)
            {
                float lat = Mathf.Lerp(-1.561f,1.561f,i/(float)rows);
                for(int j=0;j<around;j++)
                {
                    float phi = j*2*Mathf.PI/around;
                    var dir = new Vector3(Mathf.Cos(lat)*Mathf.Sin(phi),Mathf.Sin(lat),Mathf.Cos(lat)*Mathf.Cos(phi));
                    Vertex(center+tilt*Vector3.Scale(dir,radii),dye);
                }
                if(i>0) Stitch(first+(i-1)*around,around,true);
            }
        }

        public void Strand(Color dye, float depth, params Vector4[] knots)
        {
            const int sides = 10;
            int first = points.Count;
            Vector3 main = (Vector3)(knots[knots.Length-1]-knots[0]);
            Vector3 axis = Mathf.Abs(main.normalized.z) > .88f ? Vector3.up : Vector3.forward;
            for (int i=0;i<=(knots.Length-1)*4;i++)
            {
                int k=Mathf.Min(i/4,knots.Length-2);
                float t=i/4f-k;
                Vector4 a=knots[Mathf.Max(0,k-1)], b=knots[k], c=knots[k+1], d=knots[Mathf.Min(knots.Length-1,k+2)];
                Vector3 center=Curve(a,b,c,d,t);
                Vector3 tangent=(Curve(a,b,c,d,t+.001f)-Curve(a,b,c,d,t-.001f)).normalized;
                Vector3 across=Vector3.Cross(axis,tangent).normalized;
                Vector3 forward=Vector3.Cross(across,tangent);
                float radius=Mathf.Max(.0003f,Mathf.Lerp(b.w,c.w,t));
                for(int j=0;j<sides;j++)
                {
                    float angle=2*Mathf.PI*j/sides;
                    Vertex(center + radius*(across*Mathf.Sin(angle)+forward*Mathf.Cos(angle)*depth),dye);
                }
                if(i>0) Stitch(first+(i-1)*sides,sides,true);
            }
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            .5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);

        private void Vertex(Vector3 p, Color dye) { points.Add(p); colors.Add(dye); }
        private void Stitch(int row, int count, bool closed)
        {
            for(int i=0;i<(closed?count:count-1);i++)
            {
                int a=row+i,b=row+(i+1)%count;
                indices.Add(a); indices.Add(b); indices.Add(a+count);
                indices.Add(b); indices.Add(b+count); indices.Add(a+count);
            }
        }
        private void Cap(int row,int count,Vector3 center,Color dye,bool top)
        {
            int mid=points.Count;
            Vertex(center,dye);
            for(int i=0;i<count;i++)
            {
                int a=row+i,b=row+(i+1)%count;
                indices.Add(mid); indices.Add(top?a:b); indices.Add(top?b:a);
            }
        }

        public Mesh Finish(string name)
        {
            var mesh=new Mesh { name=name };
            if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

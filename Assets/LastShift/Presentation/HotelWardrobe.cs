using UnityEngine;

namespace LastShift
{
    public sealed partial class HotelView
    {
        private enum Look { Bomber, Raglan, Cardigan, Pullover, Denim, Hoodie, Scarf, Stripes }

        private sealed class Outfit
        {
            public readonly string Description;
            public readonly Look Style;
            public readonly Color Skin, Hair, Top, Accent, Pants;
            public readonly float Height, Width;
            public Outfit(string description, Look style, int skin, int hair, int top, int accent, int pants, float height, float width)
            {
                Description = description;
                Style = style;
                Skin = Tint(skin, 112);
                Hair = Tint(hair, 188);
                Top = Tint(top, 24);
                Accent = Tint(accent, 32);
                Pants = Tint(pants, 18);
                Height = height;
                Width = width;
            }

            private static Color Tint(int rgb, byte sheen) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, sheen);
        }

        // Index is the public cosmetic ID shared by room check-in, the intro and the wardrobe.
        private static readonly Outfit[] Outfits = {
            new Outfit("Plum bomber jacket and faded jeans", Look.Bomber, 0xb77b58, 0x482e25, 0x9c5265, 0xe9bd7b, 0x46566c, 1.05f, 1.12f),
            new Outfit("Oatmeal raglan tee with rust sleeves", Look.Raglan, 0xefbc96, 0xb4512e, 0xe4ca9d, 0xb55d41, 0x46535b, .93f, 1.12f),
            new Outfit("Forest cardigan over a cream tee", Look.Cardigan, 0xd4a17d, 0x56392f, 0x438568, 0xf2dbad, 0x334f5c, 1f, .93f),
            new Outfit("Ochre knit and round tortoiseshell glasses", Look.Pullover, 0xc59570, 0x2d2928, 0xc2914e, 0xf2d4a0, 0x42455a, 1.06f, .90f),
            new Outfit("Cropped denim jacket and terracotta tee", Look.Denim, 0x815038, 0x33292d, 0x6b93ab, 0xe1a07b, 0x52425a, .97f, 1.02f),
            new Outfit("Sea-blue hoodie and canvas sneakers", Look.Hoodie, 0xc18b67, 0x594037, 0x578fa0, 0xb8d8d4, 0x545466, 1.04f, 1.02f),
            new Outfit("Mulberry headscarf and a lilac tunic", Look.Scarf, 0xab7858, 0x392a27, 0xa483a7, 0x75485f, 0x45445b, 1f, .98f),
            new Outfit("Striped knit and an ochre beanie", Look.Stripes, 0xe4b995, 0x684239, 0x657e89, 0xdcb067, 0x555157, .96f, .96f)
        };

                // Ordered by the public hotel job, including conspirators' cover jobs.
        private static readonly (Look style,int top,int trim,int pants)[] StaffKit = {
            (Look.Denim,0x467B71,0xBBD0B5,0x354B46),     // Janitor
            (Look.Raglan,0xDADAD1,0x7195A2,0x465D69),   // Laundry attendant
            (Look.Bomber,0x586775,0xE5A24C,0x3D4752),   // Engineer
            (Look.Cardigan,0x797198,0xF2DED5,0x444052), // Housekeeper
            (Look.Cardigan,0x713E49,0xEBD6AE,0x332F36), // Desk clerk
            (Look.Denim,0x373E57,0xA8B6CB,0x262D3D)     // Security
        };
        private readonly Transform[,] uniforms=new Transform[8,6];
        public static string OutfitDescription(int id) => Outfits[CharacterCast.ValidId(id)].Description;

        private readonly Transform[] _figures = new Transform[Outfits.Length];
        private Camera _portraitCamera;
        private RenderTexture _portrait;

        private void DressAvatar(Avatar avatar, int id, int uniform=0)
        {
            id = CharacterCast.ValidId(id);
            if (avatar.CharacterId == id && avatar.Uniform==uniform) return;
            if (avatar.Costume != null)
            {
                avatar.Costume.gameObject.SetActive(false);
                Destroy(avatar.Costume.gameObject);
            }
            Transform model = uniform>0 ? UniformFigure(id,uniform-1) : Figure(id);
            avatar.Uniform=uniform;
            avatar.Costume = Group(CharacterCast.Name(id), avatar.Body);
            avatar.Costume.localScale = model.localScale;
            foreach (Transform part in model)
            {
                if (!part.gameObject.activeSelf) continue;
                var copy=Instantiate(part,avatar.Costume,false);
                copy.name=part.name;
            }
            avatar.LeftArm=avatar.Costume.Find("Left arm");
            avatar.RightArm=avatar.Costume.Find("Right arm");
            avatar.LeftLeg=avatar.Costume.Find("Left leg");
            avatar.RightLeg=avatar.Costume.Find("Right leg");
            avatar.CharacterId = id;
        }

        public Texture PreviewCharacter(int id)
        {
            Transform figure = Figure(CharacterCast.ValidId(id));
            if (_portraitCamera == null)
            {
                _portraitCamera = Group("Wardrobe camera", transform).gameObject.AddComponent<Camera>();
                _portraitCamera.enabled = false;
                _portraitCamera.clearFlags = CameraClearFlags.SolidColor;
                _portraitCamera.backgroundColor = new Color32(53, 65, 65, 255);
                _portraitCamera.orthographic = true;
                _portraitCamera.orthographicSize = 1.10f;
                _portraitCamera.farClipPlane = 6;
                var portraitFormat = new RenderTextureDescriptor(360,520,RenderTextureFormat.ARGB32,24) { msaaSamples=4 };
                portraitFormat.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(portraitFormat);
                _portrait = new RenderTexture(portraitFormat) { name = "Wardrobe portrait" };
                _portraitCamera.targetTexture = _portrait;
            }
            Vector3 target = figure.position + Vector3.up * .98f;
            _portraitCamera.transform.position = target + new Vector3(1.10f, .21f, 3.6f);
            _portraitCamera.transform.LookAt(target);
            var sight = Shader.GetGlobalVector("_ShiftSight");
            figure.gameObject.SetActive(true);
            try
            {
                Shader.SetGlobalVector("_ShiftSight", Vector4.zero);
                _portraitCamera.Render();
            }
            finally
            {
                Shader.SetGlobalVector("_ShiftSight", sight);
                figure.gameObject.SetActive(false);
            }
            return _portrait;
        }

        private Material _castMaterial;
        private Material _paintedCastMaterial;

        private Transform ImportCastMember(GameObject asset)
        {
            var model = Group(asset.name, transform, new Vector3(0, 0, 100));
            var imported = Instantiate(asset, model, false);
            if (_paintedCastMaterial == null)
            {
                _paintedCastMaterial = new Material(_shader) { name = "Painted Blender cast" };
                _paintedCastMaterial.SetFloat("_Figure", 2);
                _paintedCastMaterial.SetTexture("_CastAtlas", Resources.Load<Texture2D>("Cast/CastAtlas"));
            }
            foreach (var renderer in imported.GetComponentsInChildren<MeshRenderer>(true))
            {
                var part = renderer.transform;
                // Keep the FBX bind transform below a Unity-space pivot for the shared walk cycle.
                var pivot = Group(part.name, model, model.InverseTransformPoint(part.position));
                part.SetParent(pivot, true);
                renderer.sharedMaterial = _paintedCastMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            imported.SetActive(false);
            Destroy(imported);
            model.gameObject.SetActive(false);
            return model;
        }
        private static CharacterSurface.Section S(float y,float w,float d,float z=0,float x=0) =>
            new CharacterSurface.Section(y,w,d,z,x);
        private static Vector4 K(float x,float y,float z,float radius) => new Vector4(x,y,z,radius);
        private static Color Shade(Color color,float level) =>
            new Color(color.r*level,color.g*level,color.b*level,color.a);

        private Transform Figure(int id)
        {
            if (_figures[id] != null) return _figures[id];
            var asset = Resources.Load<GameObject>("Cast/" + CharacterCast.Name(id));
            if (asset != null)
            {
                _figures[id] = ImportCastMember(asset);
                return _figures[id];
            }
            return _figures[id]=TailoredFigure(id,Outfits[id],null,false);
        }

        private Transform UniformFigure(int id,int job)
        {
            if(uniforms[id,job]!=null)return uniforms[id,job];
            var person=Outfits[id];
            var kit=StaffKit[job];
            Color32 skin=person.Skin, hair=person.Hair;
            int Rgb(Color32 c)=>(c.r<<16)|(c.g<<8)|c.b;
            var outfit=new Outfit("Staff uniform",kit.style,Rgb(skin),Rgb(hair),kit.top,kit.trim,kit.pants,person.Height,person.Width);
            return uniforms[id,job]=TailoredFigure(id,outfit,Figure(id).Find("Head"),true);
        }

        private Transform TailoredFigure(int id,Outfit outfit,Transform castHead,bool uniform)
        {
            Transform model=Group(CharacterCast.Name(id),transform,new Vector3(0,0,100));
            if (_castMaterial == null)
            {
                _castMaterial=new Material(_shader) { name="Film cast" };
                _castMaterial.SetFloat("_Figure",1);
            }
            var torso=new CharacterSurface();
            Tailor(torso,outfit);
            if(uniform)torso.Oval(HotelGold,new Vector3(-.101f,1.278f,.155f),new Vector3(.038f,.014f,.006f));
            AddPart("Clothes",torso,Vector3.zero);
            if(castHead!=null)
            {
                var headCopy=Instantiate(castHead,model,false);
                headCopy.name="Head";
                headCopy.localPosition=new Vector3(0,1.49f,.012f);
            }
            else
            {
            var face=new CharacterSurface();
            SculptFace(face,Outfits[id]);
            float faceScale=outfit.Style==Look.Raglan?1.10f:outfit.Style==Look.Pullover?.94f:1;
            var head=AddPart("Head",face,new Vector3(0,1.51f,.012f));
            head.localScale=new Vector3(faceScale/(.65f+.35f*outfit.Width),faceScale,faceScale);
            head.localRotation=Quaternion.Euler(0,id%3*3-3,id%3-1);
            }
            for (int side=-1;side<=1;side+=2)
            {
                var arm=new CharacterSurface();
                SleeveAndHand(arm,outfit,side);
                AddPart(side<0?"Left arm":"Right arm",arm,new Vector3(side*.186f,1.36f,0));
                var leg=new CharacterSurface();
                JeansAndShoe(leg,outfit,side);
                AddPart(side<0?"Left leg":"Right leg",leg,new Vector3(side*.106f,.84f,0));
            }
            model.localScale = new Vector3(outfit.Width,outfit.Height,1);
            model.gameObject.SetActive(false);
            return model;

            Transform AddPart(string name,CharacterSurface surface,Vector3 pivot)
            {
                var part=Group(name,model,pivot);
                var mesh=surface.Finish(CharacterCast.Name(id)+" "+name);
                _mergedMeshes.Add(mesh);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                AddRenderer(part,_castMaterial);
                return part;
            }
        }

        private static void Tailor(CharacterSurface m,Outfit o)
        {
            Look style=o.Style;
            bool jacket=style==Look.Bomber || style==Look.Cardigan || style==Look.Denim;
            float waist=style==Look.Raglan?.215f:style==Look.Cardigan?.157f:.18f;
            float chest=style==Look.Bomber?.246f:.216f;
            float hem=style==Look.Scarf?.72f:.855f;
            var profile=new[]{S(hem,.190f,.129f),S(hem+.024f,.196f,.135f),S(.97f,waist,.14f,.006f),
                S(1.10f,waist+.012f,.146f,.01f),S(1.25f,chest,.142f,.012f),
                S(1.342f,chest+.002f,.125f),S(1.38f,.175f,.110f),S(1.406f,.094f,.085f)};
            m.Loft(jacket?o.Accent:o.Top,profile);
            if(jacket)
            {
                var outer=new CharacterSurface.Section[profile.Length];
                for(int i=0;i<outer.Length;i++)
                {
                    var v=profile[i];
                    outer[i]=S(v.Center.y-.004f,v.Radius.x+.012f,v.Radius.y+.012f,v.Center.z);
                }
                m.Panel(o.Top,20,340,outer);
                for(int s=-1;s<=1;s+=2)
                {
                    var piping=Shade(o.Top,.72f);
                    m.Strand(piping,.6f,K(s*.073f,.86f,.14f,.004f),K(s*.071f,1.04f,.157f,.005f),
                        K(s*.082f,1.23f,.157f,.006f),K(s*.071f,1.34f,.132f,.012f),K(s*.043f,1.396f,.093f,.009f));
                    m.Strand(piping,.6f,K(s*.175f,.966f,.093f,.003f),K(s*.148f,1.025f,.125f,.006f),
                        K(s*.137f,1.051f,.135f,.002f));
                    if(style==Look.Denim)
                        m.Strand(Shade(o.Top,1.24f),.75f,K(s*.093f,1.23f,.154f,.003f),
                            K(s*.142f,1.207f,.136f,.004f),K(s*.177f,1.226f,.104f,.003f));
                }
                if(style==Look.Bomber)
                {
                    m.Panel(Shade(o.Top,.73f),20,340,S(.852f,.202f,.141f),S(.865f,.207f,.144f),S(.883f,.206f,.144f));
                    m.Panel(Shade(o.Top,.76f),24,336,S(1.372f,.159f,.108f),S(1.39f,.114f,.093f),
                        S(1.425f,.093f,.083f));
                    m.Strand(HotelGold,.55f,K(.076f,1.043f,.159f,.005f),K(.077f,1.024f,.160f,.007f));
                }
                if(style==Look.Cardigan)
                    for(int i=0;i<4;i++)
                        m.Oval(Shade(o.Top,.57f),new Vector3(.077f,.907f+i*.087f,.152f),
                            new Vector3(.007f,.007f,.004f));
            }
            m.Loft(o.Skin,S(1.36f,.073f,.067f),S(1.445f,.067f,.066f),S(1.508f,.069f,.063f,.009f));
            var rib=Shade(jacket?o.Accent:o.Top,.78f);
            m.Loft(rib,S(1.393f,.098f,.087f),S(1.403f,.097f,.087f),S(1.415f,.082f,.074f));
            if(style==Look.Raglan)
                for(int s=-1;s<=1;s+=2)
                    m.Strand(Shade(o.Accent,.88f),.8f,K(s*.083f,1.394f,.076f,.006f),
                        K(s*.124f,1.347f,.103f,.007f),K(s*.173f,1.295f,.101f,.005f),K(s*.213f,1.245f,.043f,.003f));
            if(style==Look.Hoodie || style==Look.Scarf)
            {
                var collar=style==Look.Scarf?o.Accent:o.Top;
                m.Loft(collar,S(1.316f,.138f,.123f,-.025f),S(1.356f,.145f,.135f,-.03f),S(1.401f,.107f,.099f,-.016f),S(1.431f,.09f,.083f));
                if(style==Look.Hoodie)
                    for(int s=-1;s<=1;s+=2)
                        m.Strand(Paper,.8f,K(s*.052f,1.394f,.082f,.004f),K(s*.054f,1.327f,.140f,.004f),K(s*.06f,1.239f,.151f,.005f));
            }
            if(style==Look.Stripes)
                for(int i=0;i<3;i++)
                {
                    float y=1.015f+i*.071f, w=Mathf.Lerp(waist,chest,(y-.97f)/.28f);
                    m.Loft(o.Accent,S(y,w+.003f,.148f,.009f),S(y+.014f,w+.006f,.150f,.009f));
                }
            // Trouser seat joins both articulated legs under the hem.
            m.Loft(o.Pants,S(.794f,.121f,.089f,-.013f),S(.833f,.179f,.116f,-.01f),
                S(.895f,.177f,.115f),S(.924f,.158f,.10f));
        }

        private static void SleeveAndHand(CharacterSurface m,Outfit o,int side)
        {
            int s=side;
            var dye=o.Style==Look.Raglan?o.Accent:o.Top;
            bool shortSleeve=o.Style==Look.Raglan;
            float end=shortSleeve?-.242f:-.427f;
            // Wrist and elbow drift forward, giving the hanging arm a soft bend.
            m.Loft(dye,S(end,.052f,.058f,.038f,s*.088f),S(end+.025f,.065f,.066f,.030f,s*.091f),
                S(-.194f,.076f,.081f,-.011f,s*.077f),S(-.095f,.081f,.087f,-.009f,s*.051f),
                S(-.022f,.085f,.086f,0,s*.024f),S(.018f,.068f,.071f,-.005f),S(.036f,.031f,.038f,-.005f));
            if(shortSleeve)
                m.Loft(o.Skin,S(-.455f,.041f,.043f,.054f,s*.095f),S(-.34f,.057f,.056f,.027f,s*.087f),
                    S(-.229f,.061f,.06f,.024f,s*.085f));
            else
                m.Loft(Shade(dye,.78f),S(-.449f,.049f,.049f,.047f,s*.09f),S(-.426f,.055f,.058f,.037f,s*.09f));
            m.Loft(o.Skin,S(-.551f,.026f,.031f,.073f,s*.094f),S(-.525f,.047f,.045f,.069f,s*.094f),
                S(-.484f,.047f,.043f,.058f,s*.093f),S(-.442f,.038f,.039f,.049f,s*.09f));
            for(int finger=0;finger<4;finger++)
            {
                float z=.041f+finger*.019f, endY=-.585f+.008f*Mathf.Abs(finger-1);
                m.Strand(o.Skin,.92f,K(s*.103f,-.514f,z,.013f),K(s*.099f,-.55f,z+.012f,.013f),
                    K(s*.083f,endY,z+.021f,.009f),K(s*.077f,endY+.001f,z+.019f,.003f));
            }
            m.Strand(o.Skin,1,K(s*.072f,-.488f,.088f,.020f),K(s*.058f,-.515f,.11f,.017f),K(s*.061f,-.538f,.112f,.009f));
        }

        private static void JeansAndShoe(CharacterSurface m,Outfit o,int s)
        {
            float step=s*.018f;
            m.Loft(o.Pants,S(-.704f,.073f,.068f,step,s*.025f),S(-.668f,.082f,.08f,step-.005f,s*.024f),
                S(-.627f,.073f,.076f,step,s*.023f),S(-.51f,.080f,.085f,step-.012f,s*.017f),
                S(-.386f,.079f,.086f,step+.018f,s*.009f),S(-.303f,.091f,.100f,.012f,s*.01f),
                S(-.164f,.104f,.111f,-.005f),S(-.060f,.109f,.118f,-.013f),S(.043f,.091f,.106f,-.012f));
            var sole=Shade(Paper,.74f);
            var shoe=Color.Lerp(o.Pants,o.Accent,.35f);
            m.Loft(sole,S(-.831f,.085f,.139f,.048f+step,s*.025f),S(-.821f,.094f,.147f,.050f+step,s*.025f),
                S(-.795f,.093f,.145f,.05f+step,s*.025f));
            m.Loft(shoe,S(-.797f,.093f,.144f,.05f+step,s*.025f),S(-.774f,.089f,.141f,.05f+step,s*.025f),
                S(-.744f,.084f,.117f,.032f+step,s*.025f),S(-.70f,.072f,.074f,step,s*.025f));
            m.Strand(Shade(o.Pants,1.18f),.72f,K(s*.094f,-.153f,.015f,.0024f),
                K(s*.091f,-.36f,.027f+step,.0024f),K(s*.096f,-.51f,-.002f+step,.0025f),
                K(s*.101f,-.66f,.004f+step,.002f));
            for(int i=0;i<3;i++) {
                float y=-.751f+i*.010f,z=.129f-i*.017f+step;
                m.Strand(Paper,.7f,K(s*.025f-.035f,y,z,.003f),K(s*.025f,y+.005f,z+.010f,.004f),K(s*.025f+.035f,y,z,.003f));
            }
        }
    }
}

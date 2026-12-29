using UnityEngine;

namespace KeshipinXr
{
    /// <summary>Classroom materials. Textures come from the PC project's prototype look.</summary>
    public sealed class ClassroomLook
    {
        public readonly Material Desk;
        public readonly Material Leg;
        public readonly Material Foot;
        public readonly Material Floor;
        public readonly Material Wall;
        public readonly Material Chalk;
        public readonly Material Trim;
        public readonly Material Cork;
        public readonly Material Curtain;
        public readonly Material Door;
        public readonly Material Glass;
        public readonly Material Yard;
        public readonly Material YardGround;
        public readonly Material Clock;
        public readonly Material Frame;

        public ClassroomLook()
        {
            Desk = Textured("Tex_DeskGrain", Color.white, new Vector2(1.4f, 1.4f));
            Leg = Solid(new Color(0.45f, 0.48f, 0.52f));
            Foot = Solid(new Color(0.45f, 0.30f, 0.18f));
            Floor = Textured("Tex_Linoleum", Color.white, new Vector2(8f, 10f));
            Wall = Textured("Tex_WallPlaster", new Color(0.95f, 0.89f, 0.75f), new Vector2(3f, 2f));
            Chalk = Solid(new Color(0.10f, 0.36f, 0.25f));
            Trim = Solid(new Color(0.45f, 0.30f, 0.18f));
            Cork = Textured("Tex_Cork", Color.white, new Vector2(2f, 1.4f));
            Curtain = Solid(new Color(0.97f, 0.62f, 0.74f));
            Door = Solid(new Color(0.70f, 0.62f, 0.48f));
            Glass = XrMaterials.CreateGhost(new Color(0.55f, 0.72f, 0.82f, 0.35f));
            Yard = UntexturedUnlit("Tex_Schoolyard");
            YardGround = UntexturedUnlit("Tex_YardGround");
            Clock = Solid(new Color(0.96f, 0.96f, 0.94f));
            Frame = Solid(new Color(0.80f, 0.82f, 0.84f));
        }

        static Material Textured(string name, Color tint, Vector2 scale)
        {
            var material = XrMaterials.CreateLit(tint);
            material.mainTexture = Load(name);
            material.mainTextureScale = scale;
            return material;
        }

        static Material UntexturedUnlit(string name)
        {
            var material = XrMaterials.CreateUnlit(Color.white);
            material.mainTexture = Load(name);
            return material;
        }

        static Material Solid(Color color)
        {
            return XrMaterials.CreateLit(color);
        }

        static Texture2D Load(string name)
        {
            var texture = Resources.Load<Texture2D>("KeshipinXr/Classroom/" + name);
            if (texture == null)
            {
                throw new MissingReferenceException("KeshipinXr/Classroom/" + name);
            }

            texture.wrapMode = TextureWrapMode.Repeat;
            return texture;
        }
    }
}

using UnityEngine;

namespace IdeaBlock.Game
{
    /// <summary>Makes the wooden blocks and everything they are made of. All of it is generated, so there are no art files.</summary>
    public sealed class BlockFactory
    {
        public static readonly Color Weak = new Color(.95f, .38f, .26f), Strong = new Color(.45f, .80f, .42f);

        readonly Mesh mesh;
        readonly Material wood, ink;
        readonly Font font;

        public BlockFactory()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh = RoundedBox(new Vector3(TowerPhysics.Length, TowerPhysics.Height, TowerPhysics.Width), .005f);
            wood = new Material(Resources.Load<Material>("Materials/Wood")) { mainTexture = Grain() };
            ink = new Material(Resources.Load<Shader>("BlockText")) { mainTexture = font.material.mainTexture, color = new Color(.16f, .09f, .04f) };
            Font.textureRebuilt += f => { if (f == font && ink) ink.mainTexture = font.material.mainTexture; };
        }

        public BlockBody Make(Transform parent)
        {
            var go = new GameObject("Block");
            go.transform.SetParent(parent);
            var block = go.AddComponent<BlockBody>();
            block.Body = go.AddComponent<Rigidbody>();
            block.Shape = go.AddComponent<BoxCollider>();
            block.Shape.size = new Vector3(TowerPhysics.Length, TowerPhysics.Height, TowerPhysics.Width);

            block.Look = new GameObject("Look").transform;
            block.Look.SetParent(go.transform, false);
            block.Look.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            block.Wood = block.Look.gameObject.AddComponent<MeshRenderer>();
            block.Wood.material = wood;
            float shade = Random.Range(.88f, 1.06f);
            block.Tint = new Color(shade, shade * .985f, shade * .96f);
            block.Wood.material.color = block.Tint;

            // The words sit on both ends and both long sides. Text faces away from its own forward direction.
            const float off = .0004f;
            Label(block, new Vector3(0, 0, -TowerPhysics.Width / 2 - off), Quaternion.identity, .27f, .034f);
            Label(block, new Vector3(0, 0, TowerPhysics.Width / 2 + off), Quaternion.Euler(0, 180, 0), .27f, .034f);
            Label(block, new Vector3(TowerPhysics.Length / 2 + off, 0, 0), Quaternion.Euler(0, -90, 0), .088f, .022f);
            Label(block, new Vector3(-TowerPhysics.Length / 2 - off, 0, 0), Quaternion.Euler(0, 90, 0), .088f, .022f);
            return block;
        }

        void Label(BlockBody block, Vector3 at, Quaternion facing, float widest, float tallest)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(block.Look, false);
            go.transform.localPosition = at;
            go.transform.localRotation = facing;
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 64;
            text.fontStyle = FontStyle.Bold;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            var look = go.GetComponent<MeshRenderer>();
            look.sharedMaterial = ink;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<FitText>().Set(text, look, widest, tallest);
            block.Labels.Add(text);
        }

        static Texture2D Grain()
        {
            const int w = 256, h = 64;
            var t = new Texture2D(w, h, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var dark = new Color(.72f, .50f, .30f);
            var light = new Color(.90f, .71f, .48f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float wave = Mathf.PerlinNoise(x * .012f, y * .05f) * 6;
                    float ring = Mathf.PerlinNoise(x * .01f + 7, y * .35f + wave);
                    float fibre = Mathf.PerlinNoise(x * .08f, y * 1.7f + 31) * .35f;
                    t.SetPixel(x, y, Color.Lerp(dark, light, ring * .8f + fibre));
                }
            t.Apply();
            return t;
        }

        /// <summary>A box whose edges catch the light, like a sanded block.</summary>
        static Mesh RoundedBox(Vector3 size, float radius)
        {
            const int n = 6; // points along each side of a face: two for each rounded edge
            var normals = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var points = new Vector3[6 * n * n];
            var directions = new Vector3[points.Length];
            var uvs = new Vector2[points.Length];
            var triangles = new int[6 * (n - 1) * (n - 1) * 6];
            var inner = size / 2 - Vector3.one * radius;
            float[] step = { -1, -.5f, 0, 0, .5f, 1 };
            int v = 0, k = 0;
            foreach (var up in normals)
            {
                var a = new Vector3(up.y, up.z, up.x);
                var b = Vector3.Cross(up, a);
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        // The first three steps round one edge and the last three round the other.
                        var corner = up + a * (i < 3 ? -1 : 1) + b * (j < 3 ? -1 : 1);
                        var direction = (up + a * step[i] + b * step[j]).normalized;
                        points[v] = Vector3.Scale(corner, inner) + direction * radius;
                        directions[v] = direction;
                        var p = points[v];
                        uvs[v] = up.x != 0 ? new Vector2(p.z, p.y) * 4 : up.y != 0 ? new Vector2(p.x, p.z) * 4 : new Vector2(p.x, p.y) * 4;
                        if (i < n - 1 && j < n - 1)
                        {
                            triangles[k++] = v; triangles[k++] = v + n; triangles[k++] = v + 1;
                            triangles[k++] = v + 1; triangles[k++] = v + n; triangles[k++] = v + n + 1;
                        }
                        v++;
                    }
            }
            return new Mesh { name = "Block", vertices = points, normals = directions, uv = uvs, triangles = triangles };
        }
    }

    /// <summary>Scales a label to fit its face, once its text has been laid out.</summary>
    public sealed class FitText : MonoBehaviour
    {
        TextMesh text;
        MeshRenderer look;
        float widest, tallest;
        string fitted;

        public void Set(TextMesh t, MeshRenderer r, float w, float h) { text = t; look = r; widest = w; tallest = h; }

        void LateUpdate()
        {
            if (fitted == text.text) return;
            fitted = text.text;
            transform.localScale = Vector3.one;
            var size = look.localBounds.size;
            if (size.x > 0) transform.localScale = Vector3.one * Mathf.Min(widest / size.x, tallest / size.y);
        }
    }
}

using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Pila de hojas procedural para el escritorio de Miguel (sin assets externos): tres bloques ligeramente desalineados con
    /// el canto rayado de las hojas apiladas, y una hoja superior impresa (título, logo, párrafos, firma y sello).
    /// Las texturas se generan por código y se comparten. El origen de la pila está en su centro.
    /// </summary>
    public static class Act2SheetPile
    {
        static Texture2D textTexture, edgeTexture;

        /// <summary>Altura total de una pila de <paramref name="sheets"/> hojas.</summary>
        public static float Height(int sheets, float step) => Mathf.Max(3, sheets) * step;

        public static Material MakePaperMaterial(Material template, Texture2D texture)
        {
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader);
            }
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", texture);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", texture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .12f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .12f);
            return m;
        }

        /// <summary>Crea la pila con su centro en <paramref name="center"/> (mundo) y giro <paramref name="yaw"/>.</summary>
        public static Transform Build(Vector3 center, float yaw, Vector2 size, int sheets, float step, Material template)
        {
            const int slabs = 3;
            float height = Height(sheets, step);
            var root = new GameObject("Pila_Hojas_Miguel").transform;
            root.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));

            var edgeMat = MakePaperMaterial(template, EdgeTexture(Mathf.Max(2, sheets / slabs)));
            var textMat = MakePaperMaterial(template, TextTexture());

            float slabH = height / slabs;
            for (int i = 0; i < slabs; i++)
            {
                var slab = Cube(root, edgeMat, "Bloque_" + i);
                slab.localScale = new Vector3(size.x * (i == 1 ? 1.012f : 1f), slabH, size.y * (i == 1 ? .994f : 1f));
                slab.localPosition = new Vector3((i - 1) * .006f, -height * .5f + slabH * (i + .5f), (1 - i) * .005f);
                slab.localRotation = Quaternion.Euler(0f, (i - 1) * 2.5f, 0f);
            }

            var top = Cube(root, textMat, "Hoja_Superior");
            top.localScale = new Vector3(size.x, .003f, size.y);
            top.localPosition = new Vector3(.004f, height * .5f + .0015f, -.003f);
            top.localRotation = Quaternion.Euler(0f, 3f, 0f);
            return root;
        }

        static Transform Cube(Transform parent, Material material, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // ---- Texturas --------------------------------------------------------------------------------------------

        /// <summary>Hoja impresa (proporción 0.22 × 0.30): título, logo, párrafos, firma y sello.</summary>
        public static Texture2D TextTexture()
        {
            if (textTexture != null) return textTexture;
            const int W = 256, H = 349, M = 22;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int n = ((x * 73856093) ^ (y * 19349663)) & 3;
                    px[y * W + x] = new Color32((byte)(247 - n), (byte)(246 - n), (byte)(240 - n), 255);
                }

            var ink = new Color32(62, 64, 74, 255);
            var soft = new Color32(140, 142, 150, 255);
            var navy = new Color32(34, 52, 98, 255);
            var logo = new Color32(40, 92, 160, 255);
            var red = new Color32(168, 48, 48, 255);
            var rng = new System.Random(11);

            Fill(px, W, H, M, M, M + 132, M + 13, navy);              // título
            Fill(px, W, H, W - M - 26, M, W - M, M + 26, logo);       // logo
            Fill(px, W, H, M, M + 22, M + 90, M + 26, soft);          // subtítulo
            Fill(px, W, H, M, M + 40, W - M, M + 42, soft);           // regla

            int yy = M + 58;
            while (yy < H - M - 70)
            {
                int lines = rng.Next(4, 8);
                for (int i = 0; i < lines && yy < H - M - 70; i++, yy += 10)
                {
                    float frac = i == lines - 1 ? .35f + .3f * (float)rng.NextDouble() : .9f + .1f * (float)rng.NextDouble();
                    int len = (int)((W - 2 * M) * frac);
                    Fill(px, W, H, M, yy, M + len, yy + 5, ink);
                }
                yy += 12;
            }

            Fill(px, W, H, M, H - M - 26, M + 90, H - M - 24, soft);  // línea de firma
            int sx = W - M - 46, sy = H - M - 36;                     // sello (contorno)
            Fill(px, W, H, sx, sy, sx + 46, sy + 2, red);
            Fill(px, W, H, sx, sy + 16, sx + 46, sy + 18, red);
            Fill(px, W, H, sx, sy, sx + 2, sy + 18, red);
            Fill(px, W, H, sx + 44, sy, sx + 46, sy + 18, red);

            textTexture = new Texture2D(W, H, TextureFormat.RGBA32, true);
            textTexture.SetPixels32(px);
            textTexture.wrapMode = TextureWrapMode.Clamp;
            textTexture.filterMode = FilterMode.Bilinear;
            textTexture.anisoLevel = 4;
            textTexture.Apply(true);
            return textTexture;
        }

        /// <summary>Canto de las hojas apiladas: franjas finas claras con una línea más oscura entre hoja y hoja.</summary>
        public static Texture2D EdgeTexture(int sheetsPerBlock)
        {
            if (edgeTexture != null) return edgeTexture;
            const int W = 8;
            int H = Mathf.Max(8, sheetsPerBlock * 4);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                int k = y % 4;
                int sheet = y / 4;
                byte v = (byte)(k == 3 ? 196 : 243 - (sheet * 37 % 7));
                for (int x = 0; x < W; x++) px[y * W + x] = new Color32(v, v, (byte)(v - 3), 255);
            }
            edgeTexture = new Texture2D(W, H, TextureFormat.RGBA32, true);
            edgeTexture.SetPixels32(px);
            edgeTexture.wrapMode = TextureWrapMode.Clamp;
            edgeTexture.filterMode = FilterMode.Bilinear;
            edgeTexture.Apply(true);
            return edgeTexture;
        }

        // y0..y1 se miden desde el borde superior de la hoja.
        static void Fill(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y < y1; y++)
            {
                int row = h - 1 - y;
                if (row < 0 || row >= h) continue;
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++) px[row * w + x] = c;
            }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the New Year's decorations that are generated rather than modelled:
///  - "Balloons": bunches of balloons tied to the truss posts. One mesh, one draw call.
///  - "Sign2027": big block numerals on top of the back truss, in the rainbow material.
/// Both are added to (or rebuilt inside) Assets/MapVersions/NewYears.prefab.
///
/// To change where things go, how many there are or the year, edit the numbers at the top of
/// this file and run BoardGame > New Year's > Build Balloons and Sign again.
///
/// Also here: BoardGame > Board Icons, which switches the board's space icons between plain
/// white and the rainbow.
/// </summary>
public static class BuildNewYearsDecor
{
    const string PrefabPath = "Assets/MapVersions/NewYears.prefab";
    const string Folder = "Assets/BoardGame/NewYears";

    // ---- Sign ----
    const string SignText = "2027";
    static readonly Vector3 SignPosition = new Vector3(5.3f, 7.97f, 14.8f);   // bottom centre, on the back truss
    const float SignPixel = 0.4f;      // size of one block; a digit is 3 x 5 blocks
    const float SignDepth = 0.3f;

    // ---- Balloons ----
    // Where each bunch is tied (x, height, z). The bunch leans away from the board's centre.
    static readonly Vector3[] BunchAnchors =
    {
        new Vector3(-3.6f, 1.1f, -3.2f), new Vector3(14.3f, 1.1f, -3.2f),
        new Vector3(-3.6f, 1.1f, 14.7f), new Vector3(14.3f, 1.1f, 14.7f),
        new Vector3(0.7f, 1.1f, -3.1f), new Vector3(9.9f, 1.1f, -3.1f),
    };
    static readonly Vector3 BoardCentre = new Vector3(5.3f, 0f, 5.7f);
    const int BalloonsPerBunch = 7;
    const float BalloonRadius = 0.21f;
    const float StringMin = 1.5f;      // shortest and longest string
    const float StringMax = 3.0f;

    static readonly Color[] BalloonColours =
    {
        new Color(0.95f, 0.13f, 0.20f), new Color(1.00f, 0.76f, 0.10f), new Color(0.13f, 0.45f, 1.00f),
        new Color(0.18f, 0.80f, 0.35f), new Color(0.62f, 0.25f, 0.95f), new Color(1.00f, 0.35f, 0.70f),
        new Color(0.86f, 0.89f, 0.93f), new Color(1.00f, 0.48f, 0.10f),
    };

    [MenuItem("BoardGame/New Year's/Build Balloons and Sign")]
    static void BuildMenu()
    {
        string result = Build();
        Debug.Log("[BuildNewYearsDecor] " + result);
        EditorUtility.DisplayDialog("New Year's decorations", result, "OK");
    }

    public static string Build()
    {
        if (!Directory.Exists(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        Mesh balloons = SaveMesh(BuildBalloonMesh(), Folder + "/NewYears_Balloons.asset");
        Mesh sign = SaveMesh(BuildSignMesh(), Folder + "/NewYears_Sign.asset");

        Material balloonMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Balloons.mat");
        if (balloonMaterial == null)
        {
            balloonMaterial = new Material(Shader.Find("BoardGame/NewYears/Balloon"));
            AssetDatabase.CreateAsset(balloonMaterial, Folder + "/Balloons.mat");
        }
        Material rainbow = AssetDatabase.LoadAssetAtPath<Material>("Assets/BoardGame/Rainbow/RainbowBorder.mat");
        if (rainbow == null) return "Assets/BoardGame/Rainbow/RainbowBorder.mat is missing. Nothing was changed.";

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            // Mesh vertices are in world positions and the prefab sits at the origin, so the
            // objects themselves stay at zero.
            Place(root.transform, "Balloons", balloons, balloonMaterial, Vector3.zero);
            Place(root.transform, "Sign" + SignText, sign, rainbow, SignPosition);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();

        return "Built " + BunchAnchors.Length * BalloonsPerBunch + " balloons (" + balloons.triangles.Length / 3 + " triangles) and the "
            + SignText + " sign (" + sign.triangles.Length / 3 + " triangles).\nSaved " + PrefabPath;
    }

    static void Place(Transform root, string name, Mesh mesh, Material material, Vector3 position)
    {
        Transform existing = root.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        MeshFilter filter = go.GetComponent<MeshFilter>();
        if (filter == null) filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    // ------------------------------------------------------------------ Sign

    // 3 wide x 5 tall, top row first.
    static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
    {
        { '0', new[] { "###", "# #", "# #", "# #", "###" } },
        { '1', new[] { " # ", "## ", " # ", " # ", "###" } },
        { '2', new[] { "###", "  #", "###", "#  ", "###" } },
        { '3', new[] { "###", "  #", "###", "  #", "###" } },
        { '4', new[] { "# #", "# #", "###", "  #", "  #" } },
        { '5', new[] { "###", "#  ", "###", "  #", "###" } },
        { '6', new[] { "###", "#  ", "###", "# #", "###" } },
        { '7', new[] { "###", "  #", "  #", "  #", "  #" } },
        { '8', new[] { "###", "# #", "###", "# #", "###" } },
        { '9', new[] { "###", "# #", "###", "  #", "###" } },
    };

    /// <summary>Block numerals. Origin at the bottom centre; reads left to right from the -Z side.</summary>
    static Mesh BuildSignMesh()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        float digitWidth = 3 * SignPixel;
        float gap = SignPixel;
        float totalWidth = SignText.Length * digitWidth + (SignText.Length - 1) * gap;

        for (int d = 0; d < SignText.Length; d++)
        {
            string[] rows;
            if (!Font.TryGetValue(SignText[d], out rows)) continue;
            float left = -totalWidth * 0.5f + d * (digitWidth + gap);
            for (int row = 0; row < 5; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    if (rows[row][col] != '#') continue;
                    Vector3 centre = new Vector3(left + (col + 0.5f) * SignPixel, (4 - row + 0.5f) * SignPixel, 0f);
                    AddBox(vertices, normals, triangles, centre, new Vector3(SignPixel, SignPixel, SignDepth));
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddBox(List<Vector3> vertices, List<Vector3> normals, List<int> triangles, Vector3 centre, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3[] faceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 n in faceNormals)
        {
            // Two axes spanning the face.
            Vector3 a = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 b = Vector3.Cross(n, a);
            Vector3 c = centre + Vector3.Scale(n, h);
            Vector3 ha = Vector3.Scale(a, h);
            Vector3 hb = Vector3.Scale(b, h);
            int start = vertices.Count;
            vertices.Add(c - ha - hb);
            vertices.Add(c + ha - hb);
            vertices.Add(c + ha + hb);
            vertices.Add(c - ha + hb);
            for (int i = 0; i < 4; i++) normals.Add(n);
            AddTriangleFacing(vertices, triangles, start, start + 1, start + 2, n);
            AddTriangleFacing(vertices, triangles, start, start + 2, start + 3, n);
        }
    }

    /// <summary>Adds a triangle, ordered so that its front faces the same way as "facing".</summary>
    static void AddTriangleFacing(List<Vector3> vertices, List<int> triangles, int i0, int i1, int i2, Vector3 facing)
    {
        Vector3 cross = Vector3.Cross(vertices[i1] - vertices[i0], vertices[i2] - vertices[i0]);
        triangles.Add(i0);
        if (Vector3.Dot(cross, facing) >= 0f) { triangles.Add(i1); triangles.Add(i2); }
        else { triangles.Add(i2); triangles.Add(i1); }
    }

    // ------------------------------------------------------------------ Balloons

    static Mesh BuildBalloonMesh()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Color> colours = new List<Color>();
        List<Vector2> uvs = new List<Vector2>();     // x = how much it sways, y = sway offset
        List<int> triangles = new List<int>();

        System.Random random = new System.Random(2027);
        for (int bunch = 0; bunch < BunchAnchors.Length; bunch++)
        {
            Vector3 anchor = BunchAnchors[bunch];
            Vector3 outward = anchor - BoardCentre;
            outward.y = 0f;
            outward.Normalize();

            List<Vector3> centres = new List<Vector3>();
            for (int i = 0; i < BalloonsPerBunch; i++)
            {
                // Try a few spots so balloons in a bunch do not overlap.
                Vector3 centre = Vector3.zero;
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    float length = Mathf.Lerp(StringMin, StringMax, (float)random.NextDouble());
                    float spread = 0.2f + 0.22f * length;
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float distance = Mathf.Sqrt((float)random.NextDouble()) * spread;
                    centre = anchor + Vector3.up * length + outward * (0.25f * length)
                        + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                    bool clear = true;
                    foreach (Vector3 other in centres)
                    {
                        if ((other - centre).magnitude < BalloonRadius * 2.3f) { clear = false; break; }
                    }
                    if (clear) break;
                }
                centres.Add(centre);

                Color colour = BalloonColours[(bunch * 3 + i) % BalloonColours.Length].linear;
                colour.a = 1f;
                float phase = (float)random.NextDouble();
                AddBalloon(vertices, normals, colours, uvs, triangles, anchor, centre, colour, phase);
            }
        }

        Mesh mesh = new Mesh();
        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colours);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        // Room for the sway, so the bunch is not culled while part of it is still on screen.
        Bounds bounds = mesh.bounds;
        bounds.Expand(0.6f);
        mesh.bounds = bounds;
        return mesh;
    }

    static void AddBalloon(List<Vector3> vertices, List<Vector3> normals, List<Color> colours, List<Vector2> uvs,
        List<int> triangles, Vector3 anchor, Vector3 centre, Color colour, float phase)
    {
        const int Segments = 14;
        const int Stacks = 10;
        const float Tall = 1.2f;      // balloons are a little taller than they are wide

        // The balloon points along its string.
        Vector3 axis = (centre - anchor).normalized;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis);

        int start = vertices.Count;
        for (int stack = 0; stack <= Stacks; stack++)
        {
            float theta = Mathf.PI * stack / Stacks;          // 0 at the top, PI at the knot
            float y = Mathf.Cos(theta);
            float ring = Mathf.Sin(theta);
            // Narrow the lower half towards the knot.
            float narrow = y < 0f ? Mathf.Lerp(1f, 0.72f, -y) : 1f;
            for (int segment = 0; segment <= Segments; segment++)
            {
                float phi = Mathf.PI * 2f * segment / Segments;
                Vector3 unit = new Vector3(Mathf.Cos(phi) * ring * narrow, y * Tall, Mathf.Sin(phi) * ring * narrow);
                Vector3 normal = new Vector3(Mathf.Cos(phi) * ring, y / Tall, Mathf.Sin(phi) * ring).normalized;
                vertices.Add(centre + rotation * (unit * BalloonRadius));
                normals.Add(rotation * normal);
                colours.Add(colour);
                uvs.Add(new Vector2(1f, phase));
            }
        }
        for (int stack = 0; stack < Stacks; stack++)
        {
            for (int segment = 0; segment < Segments; segment++)
            {
                int a = start + stack * (Segments + 1) + segment;
                int b = a + Segments + 1;
                Vector3 facing = normals[a] + normals[b + 1];
                if (stack > 0) AddTriangleFacing(vertices, triangles, a, a + 1, b, facing);
                if (stack < Stacks - 1) AddTriangleFacing(vertices, triangles, a + 1, b + 1, b, facing);
            }
        }

        // Knot: a small cone under the balloon.
        Vector3 bottom = centre - axis * (BalloonRadius * Tall);
        Vector3 knotEnd = bottom - axis * 0.035f;
        Color dull = colour * 0.8f;
        dull.a = 0f;
        AddTube(vertices, normals, colours, uvs, triangles, bottom, 0.002f, 1f, knotEnd, 0.02f, 1f, 6, dull, phase);

        // String: from the knot down to where the bunch is tied. It sways less the lower it is.
        Color stringColour = new Color(0.8f, 0.8f, 0.8f, 0f);
        const int Pieces = 4;
        for (int piece = 0; piece < Pieces; piece++)
        {
            float t0 = (float)piece / Pieces;
            float t1 = (float)(piece + 1) / Pieces;
            AddTube(vertices, normals, colours, uvs, triangles,
                Vector3.Lerp(knotEnd, anchor, t0), 0.004f, 1f - t0,
                Vector3.Lerp(knotEnd, anchor, t1), 0.004f, 1f - t1, 3, stringColour, phase);
        }
    }

    /// <summary>An open tube between two points, with its own radius and sway amount at each end.</summary>
    static void AddTube(List<Vector3> vertices, List<Vector3> normals, List<Color> colours, List<Vector2> uvs, List<int> triangles,
        Vector3 from, float fromRadius, float fromSway, Vector3 to, float toRadius, float toSway, int sides, Color colour, float phase)
    {
        Vector3 axis = (to - from).normalized;
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 other = Vector3.Cross(axis, side);

        int start = vertices.Count;
        for (int i = 0; i <= sides; i++)
        {
            float angle = Mathf.PI * 2f * i / sides;
            Vector3 radial = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
            vertices.Add(from + radial * fromRadius);
            normals.Add(radial);
            colours.Add(colour);
            uvs.Add(new Vector2(fromSway, phase));
            vertices.Add(to + radial * toRadius);
            normals.Add(radial);
            colours.Add(colour);
            uvs.Add(new Vector2(toSway, phase));
        }
        for (int i = 0; i < sides; i++)
        {
            int a = start + i * 2;
            Vector3 facing = normals[a] + normals[a + 2];
            AddTriangleFacing(vertices, triangles, a, a + 1, a + 2, facing);
            AddTriangleFacing(vertices, triangles, a + 1, a + 3, a + 2, facing);
        }
    }

    /// <summary>Writes the mesh to disk, reusing an existing asset so references survive a rebuild.</summary>
    static Mesh SaveMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        existing.Clear();
        existing.indexFormat = mesh.indexFormat;
        existing.SetVertices(mesh.vertices);
        existing.SetNormals(mesh.normals);
        if (mesh.colors.Length == mesh.vertexCount) existing.SetColors(mesh.colors);
        if (mesh.uv.Length == mesh.vertexCount) existing.SetUVs(0, mesh.uv);
        existing.SetTriangles(mesh.triangles, 0);
        existing.bounds = mesh.bounds;
        existing.UploadMeshData(false);
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // ------------------------------------------------------------------ Board icons

    const string RainbowIconShader = "BoardGame/Rainbow/Cycle Cutout";

    [MenuItem("BoardGame/Board Icons/Rainbow")]
    static void IconsRainbowMenu()
    {
        EditorUtility.DisplayDialog("Board icons", SetIconShader(true), "OK");
    }

    [MenuItem("BoardGame/Board Icons/White (normal)")]
    static void IconsWhiteMenu()
    {
        EditorUtility.DisplayDialog("Board icons", SetIconShader(false), "OK");
    }

    /// <summary>
    /// Switches every space icon material between the Standard shader and the rainbow one. The
    /// materials are the ones ImageSettings hands out (which the mystery spin also uses) plus
    /// whatever is on the board right now. Both shaders read the same texture, colour and
    /// cutoff, so switching back restores the icon exactly.
    /// </summary>
    public static string SetIconShader(bool rainbow)
    {
        Shader target = Shader.Find(rainbow ? RainbowIconShader : "Standard");
        if (target == null) return "Shader not found. Nothing was changed.";

        HashSet<Material> materials = new HashSet<Material>();
        ImageSettings imageSettings = Object.FindObjectOfType<ImageSettings>(true);
        if (imageSettings == null) return "No ImageSettings in the open scene. Nothing was changed.";
        foreach (System.Reflection.FieldInfo field in typeof(ImageSettings).GetFields())
        {
            if (field.FieldType != typeof(Material)) continue;
            Material material = field.GetValue(imageSettings) as Material;
            if (material != null) materials.Add(material);
        }
        foreach (MeshRenderer renderer in Object.FindObjectsOfType<MeshRenderer>(true))
        {
            if (renderer.name == "SpaceImage" && renderer.sharedMaterial != null) materials.Add(renderer.sharedMaterial);
        }

        int changed = 0;
        foreach (Material material in materials)
        {
            string current = material.shader.name;
            if (current != "Standard" && current != RainbowIconShader) continue;   // not an icon material we know
            if (material.shader == target) continue;
            int queue = material.renderQueue;
            material.shader = target;
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            changed++;
        }
        AssetDatabase.SaveAssets();
        return "Switched " + changed + " of " + materials.Count + " icon materials to " + (rainbow ? "the rainbow." : "white.");
    }
}

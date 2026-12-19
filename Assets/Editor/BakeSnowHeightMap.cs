using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sets up the deep snow for the whole island: bakes how deep the undisturbed snow is at every
/// point, builds the mesh that carries it, and sizes the foot camera and trail textures to match.
///
/// Select the DeepSnow object (the parent of FootCamera and Surface) and run
/// BoardGame > Bake Snow Height Map. Run it again after moving the board, the gifts or trees.
///
/// The height map is an ordinary greyscale PNG next to the snow material (white = Max Height),
/// so it can be touched up by hand in an image editor; re-baking overwrites it.
///
/// What goes into the map:
///  - a base depth with large gentle rolls and small ripples,
///  - a few deeper drifts, stretched along the wind direction,
///  - snow banked up against tree trunks,
///  - bare ground where the board and the gifts are, with the snow sloping down to them,
///  - a taper to nothing at the island's rim.
/// </summary>
public static class BakeSnowHeightMap
{
    // The numbers that shape the snow live in SnowBakeSettings and are edited in the
    // BoardGame > Snow Settings window. They are saved to a small JSON file in the project.
    public const string SettingsPath = "Assets/BoardGame/DeepSnow/SnowBakeSettings.json";
    static SnowBakeSettings loadedSettings;

    public static SnowBakeSettings S
    {
        get
        {
            if (loadedSettings == null)
            {
                loadedSettings = new SnowBakeSettings();
                if (File.Exists(SettingsPath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(SettingsPath), loadedSettings);
            }
            return loadedSettings;
        }
    }

    public static void SaveSettings()
    {
        File.WriteAllText(SettingsPath, JsonUtility.ToJson(S, true));
        AssetDatabase.ImportAsset(SettingsPath);
    }

    public static void ResetSettings()
    {
        loadedSettings = new SnowBakeSettings();
    }

    // ---- Fixed settings (metres unless noted) ----

    // Names of objects the snow must stay off. An object matches if its name starts with one of
    // these; "Board" only counts directly under BoardGame. Everything else gets snowed over.
    static readonly string[] KeepClear = { "Board", "MergedGifts", "DiceRollerObjects" };






    const float AreaEdgeRamp = 0.35f;       // taper at the edge of the covered square (no island found)

    // Detail. Finer costs memory (textures) or triangles (mesh).
    const float HeightMapPixel = 0.035f;    // height map: metres per pixel
    const float TrailPixel = 0.0088f;       // footprint texture: metres per pixel
    const int MaxTrailResolution = 4096;
    const float MeshSpacing = 0.05f;        // distance between mesh vertices

    const float CameraBelowGround = 0.05f;
    // The foot camera starts this far below the ground, so soles resting exactly on it are not cut off.
    const float GroundMargin = 0.03f;
    const string IslandObjectName = "Cylinder";   // the ground disc at the scene root

    /// <summary>The DeepSnow object to work on: the selection if it is one, otherwise the first in the scene.</summary>
    public static Transform FindSnowInScene()
    {
        GameObject selected = Selection.activeGameObject;
        Transform root = selected != null ? FindSnowRoot(selected.transform) : null;
        if (root != null) return root;
        foreach (Camera camera in Object.FindObjectsOfType<Camera>(true))
        {
            if (camera.name == "FootCamera" && camera.transform.parent != null && camera.transform.parent.Find("Surface") != null) return camera.transform.parent;
        }
        return null;
    }

    /// <summary>Applies the settings that need no re-bake: footprint edge softness and how fast dents fill back in.</summary>
    public static void ApplyRefillTime(Transform root)
    {
        Material material = root.Find("Surface").GetComponent<MeshRenderer>().sharedMaterial;
        material.SetFloat("_EdgeSoftness", S.EdgeSoftness);
        // The shape needs a wider blur than the shading, or dent walls zigzag along the mesh triangles.
        material.SetFloat("_ShapeSoftness", Mathf.Max(S.EdgeSoftness, MeshSpacing * 1.5f));
        EditorUtility.SetDirty(material);
        CustomRenderTexture trail = material.GetTexture("_Trail") as CustomRenderTexture;
        if (trail == null || trail.material == null) return;
        // The trail shader wants the time to refill the full height range; the setting is given
        // for a dent of RefillReferenceDepth, which is easier to picture.
        trail.material.SetFloat("_RefillSeconds", S.RefillSeconds * S.MaxHeight / SnowBakeSettings.RefillReferenceDepth);
        EditorUtility.SetDirty(trail.material);
    }

    [MenuItem("BoardGame/Bake Snow Height Map")]
    static void BakeSelected()
    {
        GameObject selected = Selection.activeGameObject;
        Transform root = selected != null ? FindSnowRoot(selected.transform) : null;
        if (root == null)
        {
            EditorUtility.DisplayDialog("Bake Snow Height Map", "Select the DeepSnow object (the parent of FootCamera and Surface) first.", "OK");
            return;
        }
        string result = Bake(root);
        Debug.Log("[BakeSnowHeightMap] " + result);
        EditorUtility.DisplayDialog("Bake Snow Height Map", result, "OK");
    }

    static Transform FindSnowRoot(Transform t)
    {
        while (t != null)
        {
            if (t.Find("FootCamera") != null && t.Find("Surface") != null) return t;
            t = t.parent;
        }
        return null;
    }

    /// <summary>Bakes everything for one DeepSnow object and wires it into its material, mesh, camera and textures.</summary>
    public static string Bake(Transform root)
    {
        MeshRenderer surface = root.Find("Surface").GetComponent<MeshRenderer>();
        MeshFilter surfaceFilter = surface.GetComponent<MeshFilter>();
        Camera footCamera = root.Find("FootCamera").GetComponent<Camera>();
        Material material = surface.sharedMaterial;
        string materialPath = AssetDatabase.GetAssetPath(material);
        if (string.IsNullOrEmpty(materialPath)) return "The Surface material is not a saved asset.";
        string folder = Path.GetDirectoryName(materialPath).Replace('\\', '/');

        // What the snow must stay off, what it piles up against, and the island it lies on.
        List<Rect> clearZones = new List<Rect>();
        List<Vector3> trunks = new List<Vector3>();     // x, z, radius
        Vector4 island = Vector4.zero;                   // x, z, radius, top height (radius 0 = none found)
        CollectScene(root, clearZones, trunks, ref island);

        // The square to cover: the whole island if there is one, otherwise whatever the material says.
        Vector2 centre;
        float size;
        float groundY;
        bool hasIsland = island.z > 0f;
        if (hasIsland)
        {
            centre = new Vector2(island.x, island.y);
            size = Mathf.Ceil(island.z * 2f + 0.5f);
            groundY = island.w;
        }
        else
        {
            Vector4 area = material.GetVector("_Area");
            centre = new Vector2(area.x, area.y);
            size = area.z;
            groundY = root.position.y;
        }

        int resolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(size / HeightMapPixel)), 256, 2048);
        float[] heights = ComputeHeights(resolution, centre, size, clearZones, trunks, island, hasIsland);

        float deepest = 0f;
        float total = 0f;
        ushort[] pixels = new ushort[heights.Length];
        for (int i = 0; i < heights.Length; i++)
        {
            pixels[i] = (ushort)Mathf.RoundToInt(heights[i] / S.MaxHeight * 65535f);
            deepest = Mathf.Max(deepest, heights[i]);
            total += heights[i];
        }

        string texturePath = folder + "/" + root.name + "_SnowHeight.png";
        SaveHeightMap(pixels, resolution, texturePath);

        Undo.RecordObjects(new Object[] { material, footCamera, footCamera.transform, surface.transform, root }, "Bake Snow Height Map");

        // Mesh: a grid lying on the ground, only where there is snow.
        string meshPath = folder + "/" + root.name + "_SnowMesh.asset";
        Mesh mesh = BuildMesh(heights, resolution, size);
        Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (saved == null)
        {
            AssetDatabase.CreateAsset(mesh, meshPath);
            saved = mesh;
        }
        else
        {
            saved.Clear();
            saved.indexFormat = mesh.indexFormat;
            saved.SetVertices(mesh.vertices);
            saved.SetNormals(mesh.normals);
            saved.SetUVs(0, mesh.uv);
            saved.SetTriangles(mesh.triangles, 0);
            saved.bounds = mesh.bounds;
            saved.UploadMeshData(false);
            EditorUtility.SetDirty(saved);
            Object.DestroyImmediate(mesh);
        }
        surfaceFilter.sharedMesh = saved;
        EditorUtility.SetDirty(surfaceFilter);

        // Place everything on the area: root at its centre on the ground, mesh at the root,
        // camera just under the ground looking up at the whole square.
        root.position = new Vector3(centre.x, groundY, centre.y);
        root.rotation = Quaternion.identity;
        surface.transform.localPosition = Vector3.zero;
        surface.transform.localRotation = Quaternion.identity;
        footCamera.transform.localPosition = new Vector3(0f, -(CameraBelowGround + GroundMargin), 0f);
        footCamera.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        footCamera.orthographic = true;
        footCamera.orthographicSize = size * 0.5f;
        footCamera.nearClipPlane = CameraBelowGround;
        footCamera.farClipPlane = CameraBelowGround + GroundMargin + S.MaxHeight;

        material.SetTexture("_HeightMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        material.SetFloat("_MaxHeight", S.MaxHeight);
        ApplyRefillTime(root);
        material.SetVector("_Area", new Vector4(centre.x, centre.y, size, 0f));
        // The camera looks up, so its image runs +X to the right and -Z upwards.
        material.SetVector("_AreaDirection", new Vector4(1f, -1f, 0f, 0f));

        // Footprint textures at the same density everywhere.
        int trailResolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(size / TrailPixel)), 256, MaxTrailResolution);
        ResizeTexture(footCamera.targetTexture, trailResolution);
        ResizeTexture(material.GetTexture("_Trail") as RenderTexture, trailResolution);
        SetUpTrail(material);

        EditorUtility.SetDirty(material);
        EditorUtility.SetDirty(footCamera);
        EditorUtility.SetDirty(footCamera.transform);
        EditorUtility.SetDirty(surface.transform);
        EditorUtility.SetDirty(root);
        AssetDatabase.SaveAssets();

        float average = total / heights.Length;
        return "Snow covers " + size + " m square" + (hasIsland ? " (the island)" : "") + ".\n"
             + "Height map " + resolution + " px, deepest " + (deepest * 100f).ToString("F0") + " cm, average " + (average * 100f).ToString("F0") + " cm.\n"
             + "Mesh " + saved.vertexCount + " vertices, " + (saved.triangles.Length / 3) + " triangles.\n"
             + "Footprint textures " + trailResolution + " px (" + (size / trailResolution * 100f).ToString("F2") + " cm per pixel).\n"
             + "Kept clear: " + clearZones.Count + " zone(s). Trunks piled against: " + trunks.Count + ".";
    }

    /// <summary>Snow depth in metres per pixel; pixel (0,0) is the -X/-Z corner of the area.</summary>
    static float[] ComputeHeights(int resolution, Vector2 centre, float size, List<Rect> clearZones, List<Vector3> trunks, Vector4 island, bool hasIsland)
    {
        float windRad = S.WindAngle * Mathf.Deg2Rad;
        Vector2 windDir = new Vector2(Mathf.Cos(windRad), Mathf.Sin(windRad));
        Vector2 crossDir = new Vector2(-windDir.y, windDir.x);

        float[] heights = new float[resolution * resolution];
        for (int py = 0; py < resolution; py++)
        {
            for (int px = 0; px < resolution; px++)
            {
                float u = (px + 0.5f) / resolution;
                float v = (py + 0.5f) / resolution;
                Vector2 p = centre + new Vector2(u - 0.5f, v - 0.5f) * size;

                // Where the snow is allowed at all. Work this out first: most of the square may be bare.
                float keep = 1f;
                if (hasIsland)
                {
                    float fromRim = island.z - Vector2.Distance(p, new Vector2(island.x, island.y));
                    keep = Mathf.SmoothStep(0f, 1f, fromRim / S.RimRamp);
                }
                else
                {
                    float fromEdge = (0.5f - Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f))) * size;
                    keep = Mathf.SmoothStep(0f, 1f, fromEdge / AreaEdgeRamp);
                }
                for (int i = 0; i < clearZones.Count && keep > 0f; i++)
                {
                    keep = Mathf.Min(keep, Mathf.SmoothStep(0f, 1f, (DistanceToRect(p, clearZones[i]) - S.ClearMargin) / S.ClearRamp));
                }
                if (keep <= 0f) continue;

                float h = S.BaseDepth;
                h += (Mathf.PerlinNoise(p.x / S.RollSize + 31.7f, p.y / S.RollSize + 12.3f) - 0.5f) * 2f * S.RollAmount;
                h += (Mathf.PerlinNoise(p.x / S.RippleSize + 5.1f, p.y / S.RippleSize + 77.9f) - 0.5f) * 2f * S.RippleAmount;

                float along = Vector2.Dot(p, windDir) / S.DriftLength;
                float across = Vector2.Dot(p, crossDir) / S.DriftWidth;
                float drift = Mathf.Clamp01((Mathf.PerlinNoise(along + 140.2f, across + 9.4f) - S.DriftCoverage) / (1f - S.DriftCoverage));
                h += Mathf.Pow(drift, 1.5f) * S.DriftAmount;

                for (int i = 0; i < trunks.Count; i++)
                {
                    float dx = p.x - trunks[i].x;
                    float dy = p.y - trunks[i].y;
                    float d = Mathf.Max(Mathf.Sqrt(dx * dx + dy * dy) - trunks[i].z, 0f);
                    if (d < S.TrunkPileReach * 5f) h += S.TrunkPile * Mathf.Exp(-d / S.TrunkPileReach);
                }

                heights[py * resolution + px] = Mathf.Clamp(h, 0f, S.MaxHeight) * keep;
            }
        }
        return heights;
    }

    /// <summary>Saves as a 16-bit greyscale PNG (8 bits would show as terraces in the lighting).</summary>
    static void SaveHeightMap(ushort[] pixels, int resolution, string texturePath)
    {
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.R16, false, true);
        texture.SetPixelData(pixels, 0);
        texture.Apply();
        File.WriteAllBytes(texturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(texturePath);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        importer.textureType = TextureImporterType.SingleChannel;
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
        importer.SetTextureSettings(settings);
        importer.sRGBTexture = false;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        TextureImporterPlatformSettings platform = importer.GetDefaultPlatformTextureSettings();
        platform.format = TextureImporterFormat.R16;
        platform.maxTextureSize = 4096;
        importer.SetPlatformTextureSettings(platform);
        importer.SaveAndReimport();
    }

    /// <summary>A flat grid centred on the origin, with cells only where the height map has snow nearby.</summary>
    static Mesh BuildMesh(float[] heights, int resolution, float size)
    {
        int cells = Mathf.Max(Mathf.RoundToInt(size / MeshSpacing), 1);
        int row = cells + 1;

        // Does grid point (x, z) have snow? Sample the height map there.
        bool[] snowy = new bool[row * row];
        for (int z = 0; z <= cells; z++)
        {
            for (int x = 0; x <= cells; x++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(x / (float)cells * resolution), 0, resolution - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(z / (float)cells * resolution), 0, resolution - 1);
                snowy[z * row + x] = heights[py * resolution + px] > 0.002f;
            }
        }

        int[] vertexIndex = new int[row * row];
        for (int i = 0; i < vertexIndex.Length; i++) vertexIndex[i] = -1;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        for (int z = 0; z < cells; z++)
        {
            for (int x = 0; x < cells; x++)
            {
                // Keep the cell if it, or any cell touching it, has snow (so the edge is covered).
                bool keep = false;
                for (int dz = -1; dz <= 2 && !keep; dz++)
                {
                    for (int dx = -1; dx <= 2 && !keep; dx++)
                    {
                        int nx = x + dx;
                        int nz = z + dz;
                        if (nx >= 0 && nx <= cells && nz >= 0 && nz <= cells && snowy[nz * row + nx]) keep = true;
                    }
                }
                if (!keep) continue;

                int a = GetVertex(x, z, cells, size, vertexIndex, vertices, uvs);
                int b = GetVertex(x, z + 1, cells, size, vertexIndex, vertices, uvs);
                int c = GetVertex(x + 1, z, cells, size, vertexIndex, vertices, uvs);
                int d = GetVertex(x + 1, z + 1, cells, size, vertexIndex, vertices, uvs);
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(b); triangles.Add(d);
            }
        }

        Vector3[] normals = new Vector3[vertices.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;

        Mesh mesh = new Mesh();
        mesh.name = "SnowMesh";
        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        // The shader lifts the vertices by up to the max height; the bounds have to cover that.
        mesh.bounds = new Bounds(new Vector3(0f, S.MaxHeight * 0.5f, 0f), new Vector3(size, S.MaxHeight, size));
        return mesh;
    }

    static int GetVertex(int x, int z, int cells, float size, int[] vertexIndex, List<Vector3> vertices, List<Vector2> uvs)
    {
        int key = z * (cells + 1) + x;
        if (vertexIndex[key] >= 0) return vertexIndex[key];
        float u = x / (float)cells;
        float v = z / (float)cells;
        vertexIndex[key] = vertices.Count;
        vertices.Add(new Vector3((u - 0.5f) * size, 0f, (v - 0.5f) * size));
        uvs.Add(new Vector2(u, v));
        return vertexIndex[key];
    }

    static void ResizeTexture(RenderTexture texture, int resolution)
    {
        if (texture == null || (texture.width == resolution && texture.height == resolution)) return;
        texture.Release();
        texture.width = resolution;
        texture.height = resolution;
        EditorUtility.SetDirty(texture);
    }

    /// <summary>Gives the trail texture what its update shader and the snow shader rely on.</summary>
    static void SetUpTrail(Material snowMaterial)
    {
        CustomRenderTexture trail = snowMaterial.GetTexture("_Trail") as CustomRenderTexture;
        if (trail == null) return;

        // The snow shader reads the trail's blurred mip levels to smooth dent edges.
        if (!trail.useMipMap || !trail.autoGenerateMips || trail.filterMode != FilterMode.Trilinear)
        {
            trail.Release();
            trail.useMipMap = true;
            trail.autoGenerateMips = true;
            trail.filterMode = FilterMode.Trilinear;
            EditorUtility.SetDirty(trail);
        }

        // The update shader measures dents against the same height map the surface uses.
        if (trail.material != null)
        {
            trail.material.SetTexture("_HeightMap", snowMaterial.GetTexture("_HeightMap"));
            trail.material.SetVector("_AreaDirection", snowMaterial.GetVector("_AreaDirection"));
            trail.material.SetFloat("_BelowGround", GroundMargin / S.MaxHeight);
            EditorUtility.SetDirty(trail.material);
        }
    }

    static void CollectScene(Transform snowRoot, List<Rect> clearZones, List<Vector3> trunks, ref Vector4 island)
    {
        foreach (GameObject sceneRoot in snowRoot.gameObject.scene.GetRootGameObjects())
        {
            if (sceneRoot.name == IslandObjectName)
            {
                Renderer ground = sceneRoot.GetComponent<Renderer>();
                if (ground != null) island = new Vector4(ground.bounds.center.x, ground.bounds.center.z, ground.bounds.extents.x, ground.bounds.max.y);
            }

            foreach (Transform t in sceneRoot.GetComponentsInChildren<Transform>(false))
            {
                if (t.IsChildOf(snowRoot)) continue;
                string name = t.name;

                foreach (string prefix in KeepClear)
                {
                    if (!name.StartsWith(prefix)) continue;
                    if (prefix == "Board" && (name != "Board" || t.parent == null || t.parent.name != "BoardGame")) continue;
                    AddBounds(t, clearZones);
                }

                // Trunks: the scenery trees. Only the trunk matters, not the whole canopy.
                if ((name.StartsWith("Tree_") || name.StartsWith("SnowyDeadTree") || name == "ChristmasTree") && t.GetComponent<MeshRenderer>() != null)
                {
                    float radius = Mathf.Clamp(0.07f * t.lossyScale.x, 0.2f, 0.5f);
                    trunks.Add(new Vector3(t.position.x, t.position.z, radius));
                }
            }
        }
    }

    static void AddBounds(Transform t, List<Rect> zones)
    {
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(false);
        bool any = false;
        Bounds bounds = new Bounds();
        foreach (Renderer r in renderers)
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (any) zones.Add(Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z));
    }

    /// <summary>Distance from a point to a rectangle; 0 inside it.</summary>
    static float DistanceToRect(Vector2 p, Rect r)
    {
        float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
        float dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }
}

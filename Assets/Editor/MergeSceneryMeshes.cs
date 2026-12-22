using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Merges many copies of a scenery mesh under the selected object into one mesh per material,
/// so they cost one draw call per material instead of one per object.
///
/// Two flavours:
///  - Baubles and gifts (no colliders): the originals are moved, disabled and tagged EditorOnly
///    (not uploaded), into a "BaubleOriginals" / "GiftOriginals" child.
///  - Ice floes (walkable): the originals stay where they are with only their MeshRenderer
///    turned off, so their colliders keep working.
///
/// To rearrange: move the originals (enable the holder / renderers to see them), then run the
/// menu item again. The merged meshes are rebuilt in place.
///
/// The merged objects live next to their originals: if a holder (or an earlier merged object)
/// already exists somewhere under the selection, its parent is used as the group and the merged
/// meshes are built relative to that parent. So a group such as ChristmasStuff/ChristmasTree can
/// be moved as one unit, and it does not matter whether you select the group or its root.
/// </summary>
public static class MergeSceneryMeshes
{
    const string MeshFolder = "Assets/BoardGame/MergedMeshes";

    [MenuItem("BoardGame/Merge Christmas Baubles")]
    static void MergeBaublesMenu()
    {
        RunOnSelection("bauble", "MergedBaubles_", "BaubleOriginals");
    }

    [MenuItem("BoardGame/Merge Christmas Gifts")]
    static void MergeGiftsMenu()
    {
        RunOnSelection("Gifts", "MergedGifts_", "GiftOriginals");
    }

    [MenuItem("BoardGame/Merge Ice Floes")]
    static void MergeIceFloesMenu()
    {
        RunOnSelection("IceFloeLow", "MergedIceFloes_", null);
    }

    // New Year's stage set. Everything stays in place with its renderer off: some of it has
    // colliders, scripts or particle systems on the same object.
    static readonly string[] NewYearsPrefixes = { "Truss01", "Speakers01", "SmokeMachine01", "FlameMachine01" };

    [MenuItem("BoardGame/Merge New Year's Stage Set")]
    static void MergeNewYearsMenu()
    {
        GameObject selected = Selection.activeGameObject;
        string prefabPath = selected == null ? null : GetPrefabAssetPath(selected);
        if (prefabPath == null)
        {
            EditorUtility.DisplayDialog("Merge Scenery", "Select the NewYears prefab instance first.", "OK");
            return;
        }
        string result = MergeNewYearsInPrefab(prefabPath);
        Debug.Log("[MergeSceneryMeshes] " + result);
        EditorUtility.DisplayDialog("Merge Scenery", result, "OK");
    }

    public static string MergeNewYearsInPrefab(string prefabPath)
    {
        List<string> results = new List<string>();
        foreach (string prefix in NewYearsPrefixes)
        {
            results.Add(MergeInPrefab(prefabPath, prefix, "Merged" + prefix + "_", null, true));
        }
        return string.Join("\n\n", results);
    }

    // Entry points for a specific prefab asset (used from scripts).
    public static string MergeBaublesInPrefab(string prefabPath)
    {
        return MergeInPrefab(prefabPath, "bauble", "MergedBaubles_", "BaubleOriginals");
    }

    public static string MergeGiftsInPrefab(string prefabPath)
    {
        return MergeInPrefab(prefabPath, "Gifts", "MergedGifts_", "GiftOriginals");
    }

    public static string MergeIceFloesInPrefab(string prefabPath)
    {
        return MergeInPrefab(prefabPath, "IceFloeLow", "MergedIceFloes_", null);
    }

    /// <param name="sourcePrefix">Objects whose name starts with this (case-insensitive) are merged.</param>
    /// <param name="mergedPrefix">Name prefix for the merged objects and their mesh assets.</param>
    /// <param name="originalsHolder">Child to park the originals in (disabled, EditorOnly).
    /// Null keeps them in place and only disables their renderers, preserving colliders.</param>
    static void RunOnSelection(string sourcePrefix, string mergedPrefix, string originalsHolder)
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("Merge Scenery", "Select the object that holds the meshes (e.g. ChristmasStuff) first.", "OK");
            return;
        }

        string result;
        string prefabPath = GetPrefabAssetPath(selected);
        if (prefabPath != null)
        {
            result = MergeInPrefab(prefabPath, sourcePrefix, mergedPrefix, originalsHolder);
        }
        else
        {
            Undo.RegisterFullObjectHierarchyUndo(selected, "Merge Scenery");
            result = MergeUnder(selected.transform, selected.name, sourcePrefix, mergedPrefix, originalsHolder);
            EditorUtility.SetDirty(selected);
        }
        Debug.Log("[MergeSceneryMeshes] " + result);
        EditorUtility.DisplayDialog("Merge Scenery", result, "OK");
    }

    /// <summary>Returns the prefab asset to edit for this selection, or null for a plain scene object.</summary>
    static string GetPrefabAssetPath(GameObject go)
    {
        if (PrefabUtility.IsPartOfPrefabAsset(go))
        {
            return AssetDatabase.GetAssetPath(go.transform.root.gameObject);
        }
        if (PrefabUtility.IsPartOfPrefabInstance(go))
        {
            GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab")) return path;
        }
        return null;
    }

    /// <summary>Opens the prefab asset, merges, and saves it.</summary>
    static string MergeInPrefab(string prefabPath, string sourcePrefix, string mergedPrefix, string originalsHolder, bool keepShadows = false)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            string label = Path.GetFileNameWithoutExtension(prefabPath);
            string result = MergeUnder(root.transform, label, sourcePrefix, mergedPrefix, originalsHolder, keepShadows);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return result + "\nSaved " + prefabPath;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <param name="keepShadows">True: the merged mesh casts and receives shadows as the first
    /// original does. False: it casts none (right for small decorations).</param>
    static string MergeUnder(Transform root, string label, string sourcePrefix, string mergedPrefix, string originalsHolder, bool keepShadows = false)
    {
        // Sources include originals already processed by an earlier run (parked in the holder, or
        // with their renderer off). Merged outputs are excluded.
        string prefixLower = sourcePrefix.ToLowerInvariant();
        List<MeshRenderer> sources = root.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.name.ToLowerInvariant().StartsWith(prefixLower))
            .Where(r => !r.name.StartsWith(mergedPrefix))
            .Where(r => r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null)
            .ToList();

        if (sources.Count == 0) return "No objects named '" + sourcePrefix + "*' with a mesh found under " + root.name + ".";

        MeshRenderer multiMat = sources.FirstOrDefault(r => r.sharedMaterials.Length != 1 || r.sharedMaterials[0] == null);
        if (multiMat != null) return "Aborted: '" + multiMat.name + "' does not have exactly one material. Nothing was changed.";

        if (!Directory.Exists(MeshFolder))
        {
            Directory.CreateDirectory(MeshFolder);
            AssetDatabase.Refresh();
        }

        // The parent group is wherever an earlier run (or the user) put the holder / merged
        // objects; on a first run with nothing in place it is the root itself.
        List<Transform> oldMerged = root.GetComponentsInChildren<Transform>(true)
            .Where(t => t != root && t.name.StartsWith(mergedPrefix))
            .ToList();
        Transform holder = originalsHolder == null ? null : root.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t != root && t.name == originalsHolder);
        Transform parentGroup = root;
        if (holder != null) parentGroup = holder.parent;
        else if (oldMerged.Count > 0) parentGroup = oldMerged[0].parent;

        // Remove merged objects from an earlier run; they are rebuilt below.
        foreach (Transform old in oldMerged) Object.DestroyImmediate(old.gameObject);

        Matrix4x4 worldToRoot = parentGroup.worldToLocalMatrix;
        int layer = sources[0].gameObject.layer;
        List<string> lines = new List<string>();

        foreach (IGrouping<Material, MeshRenderer> group in sources.GroupBy(r => r.sharedMaterials[0]).OrderBy(g => g.Key.name))
        {
            Material material = group.Key;
            Mesh mesh = BuildMesh(group.ToList(), worldToRoot);
            mesh = SaveMesh(mesh, MeshFolder + "/" + label + "_" + mergedPrefix + material.name + ".asset");

            GameObject merged = new GameObject(mergedPrefix + material.name);
            merged.layer = layer;
            merged.transform.SetParent(parentGroup, false);
            merged.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = merged.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = keepShadows ? group.First().shadowCastingMode : ShadowCastingMode.Off;
            if (keepShadows) renderer.receiveShadows = group.First().receiveShadows;

            lines.Add(group.Count() + " x " + material.name + " -> " + mesh.vertexCount + " verts");
        }

        string kept;
        if (originalsHolder != null)
        {
            // Park the originals: disabled, and EditorOnly so they are stripped from the uploaded world.
            if (holder == null)
            {
                holder = new GameObject(originalsHolder).transform;
                holder.SetParent(parentGroup, false);
            }
            foreach (MeshRenderer source in sources)
            {
                if (source.transform.parent != holder) source.transform.SetParent(holder, true);
            }
            holder.gameObject.tag = "EditorOnly";
            holder.gameObject.SetActive(false);
            kept = "Originals parked in '" + originalsHolder + "' (disabled, EditorOnly).";
        }
        else
        {
            // Keep the originals in place so their colliders still work; just stop drawing them.
            foreach (MeshRenderer source in sources) source.enabled = false;
            kept = "Originals left in place with their renderers off (colliders unchanged).";
        }

        AssetDatabase.SaveAssets();
        return "Merged " + sources.Count + " objects into " + lines.Count + " mesh(es):\n" + string.Join("\n", lines) + "\n" + kept;
    }

    static Mesh BuildMesh(List<MeshRenderer> renderers, Matrix4x4 worldToRoot)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        // Tangents are what normal maps are lit with. Only kept when every source has them.
        List<Vector4> tangents = new List<Vector4>();
        bool allHaveTangents = renderers.All(r =>
        {
            Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
            return m.tangents.Length == m.vertexCount;
        });

        foreach (MeshRenderer renderer in renderers)
        {
            Mesh source = renderer.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 toRoot = worldToRoot * renderer.transform.localToWorldMatrix;
            Matrix4x4 normalMatrix = toRoot.inverse.transpose;
            bool mirrored = toRoot.determinant < 0;

            int offset = vertices.Count;
            Vector3[] srcVertices = source.vertices;
            Vector3[] srcNormals = source.normals;
            Vector2[] srcUvs = source.uv;
            Vector4[] srcTangents = allHaveTangents ? source.tangents : null;

            for (int i = 0; i < srcVertices.Length; i++)
            {
                if (allHaveTangents)
                {
                    Vector3 t = toRoot.MultiplyVector(srcTangents[i]).normalized;
                    tangents.Add(new Vector4(t.x, t.y, t.z, mirrored ? -srcTangents[i].w : srcTangents[i].w));
                }
                vertices.Add(toRoot.MultiplyPoint3x4(srcVertices[i]));
                normals.Add(i < srcNormals.Length ? normalMatrix.MultiplyVector(srcNormals[i]).normalized : Vector3.up);
                uvs.Add(i < srcUvs.Length ? srcUvs[i] : Vector2.zero);
            }

            int[] srcTriangles = source.triangles;
            for (int i = 0; i < srcTriangles.Length; i += 3)
            {
                // A mirrored (negative scale) object needs its winding flipped to stay front-facing.
                triangles.Add(offset + srcTriangles[i]);
                triangles.Add(offset + srcTriangles[mirrored ? i + 2 : i + 1]);
                triangles.Add(offset + srcTriangles[mirrored ? i + 1 : i + 2]);
            }
        }

        Mesh mesh = new Mesh();
        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        if (allHaveTangents) mesh.SetTangents(tangents);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Writes the mesh to disk, reusing an existing asset so references survive a re-run.</summary>
    static Mesh SaveMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        // Rewrite the existing asset through the Mesh API. (EditorUtility.CopySerialized updates
        // the saved data but leaves the old vertex buffers on the GPU, so the mesh keeps drawing
        // its previous shape until the asset is reloaded.)
        existing.Clear();
        existing.indexFormat = mesh.indexFormat;
        existing.SetVertices(mesh.vertices);
        existing.SetNormals(mesh.normals);
        existing.SetUVs(0, mesh.uv);
        if (mesh.tangents.Length == mesh.vertexCount) existing.SetTangents(mesh.tangents);
        existing.SetTriangles(mesh.triangles, 0);
        existing.RecalculateBounds();
        existing.UploadMeshData(false);
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }
}

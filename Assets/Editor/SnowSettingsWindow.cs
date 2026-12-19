using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The numbers that shape the deep snow. Edited in BoardGame > Snow Settings, saved to
/// Assets/BoardGame/DeepSnow/SnowBakeSettings.json, and read by BakeSnowHeightMap.
/// Distances are in metres.
/// </summary>
[Serializable]
public class SnowBakeSettings
{
    // Dent depth the refill time is quoted for.
    public const float RefillReferenceDepth = 0.15f;

    public float MaxHeight = 0.40f;         // deepest the snow can ever be; also the foot camera's range
    public float BaseDepth = 0.14f;

    public float RollSize = 3.5f;           // large gentle unevenness
    public float RollAmount = 0.05f;
    public float RippleSize = 0.9f;         // small unevenness
    public float RippleAmount = 0.015f;

    public float DriftLength = 5.0f;        // drifts are long along the wind...
    public float DriftWidth = 1.6f;         // ...and narrow across it
    public float DriftAmount = 0.16f;
    public float DriftCoverage = 0.45f;     // 0 = drifts everywhere, 1 = none
    public float WindAngle = 30f;           // degrees, direction the drifts run

    public float TrunkPile = 0.10f;         // extra snow banked against tree trunks
    public float TrunkPileReach = 0.45f;

    public float ClearMargin = 0.10f;       // bare ground kept around the board and gifts
    public float ClearRamp = 0.60f;         // distance over which the snow rises to full depth
    public float RimRamp = 1.5f;            // taper at the island's rim

    public float RefillSeconds = 45f;       // time for a 15 cm dent to fill back in
    public float EdgeSoftness = 0.05f;      // how far the edge of a footprint is smoothed
}

/// <summary>Sliders for the snow, with a button to re-bake it.</summary>
public class SnowSettingsWindow : EditorWindow
{
    Vector2 scroll;
    string lastResult = "";

    [MenuItem("BoardGame/Snow Settings")]
    static void Open()
    {
        GetWindow<SnowSettingsWindow>("Snow Settings").minSize = new Vector2(360, 420);
    }

    void OnGUI()
    {
        SnowBakeSettings s = BakeSnowHeightMap.S;
        Transform snow = BakeSnowHeightMap.FindSnowInScene();
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.HelpBox("Depths are in centimetres, distances in metres. Changes to the shape of the snow only show after Bake (about 10 seconds). The refill time applies straight away.", MessageType.None);

        EditorGUI.BeginChangeCheck();

        EditorGUILayout.LabelField("Depth", EditorStyles.boldLabel);
        s.BaseDepth = Centimetres("Typical depth", "How deep the snow is before rolls and drifts are added.", s.BaseDepth, 2f, 60f);
        s.MaxHeight = Centimetres("Deepest allowed", "Nothing is ever deeper than this. Also how high above the ground feet are tracked.", s.MaxHeight, 10f, 100f);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Unevenness", EditorStyles.boldLabel);
        s.RollAmount = Centimetres("Rolls: height", "Large gentle highs and lows, added to and taken off the typical depth.", s.RollAmount, 0f, 30f);
        s.RollSize = EditorGUILayout.Slider(new GUIContent("Rolls: size (m)", "Distance from one high to the next."), s.RollSize, 0.5f, 12f);
        s.RippleAmount = Centimetres("Ripples: height", "Small-scale lumpiness.", s.RippleAmount, 0f, 10f);
        s.RippleSize = EditorGUILayout.Slider(new GUIContent("Ripples: size (m)"), s.RippleSize, 0.2f, 3f);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Drifts", EditorStyles.boldLabel);
        s.DriftAmount = Centimetres("Height", "Extra depth at the top of a drift.", s.DriftAmount, 0f, 60f);
        s.DriftCoverage = EditorGUILayout.Slider(new GUIContent("Rarity", "0 = drifts everywhere, 1 = none."), s.DriftCoverage, 0f, 0.95f);
        s.DriftLength = EditorGUILayout.Slider(new GUIContent("Length (m)"), s.DriftLength, 1f, 15f);
        s.DriftWidth = EditorGUILayout.Slider(new GUIContent("Width (m)"), s.DriftWidth, 0.5f, 8f);
        s.WindAngle = EditorGUILayout.Slider(new GUIContent("Wind direction (degrees)", "The direction the drifts run."), s.WindAngle, 0f, 180f);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Around things", EditorStyles.boldLabel);
        s.TrunkPile = Centimetres("Banked against trunks", "Extra snow piled at the foot of each tree.", s.TrunkPile, 0f, 40f);
        s.TrunkPileReach = EditorGUILayout.Slider(new GUIContent("Trunk bank reach (m)"), s.TrunkPileReach, 0.1f, 2f);
        s.ClearMargin = EditorGUILayout.Slider(new GUIContent("Bare margin (m)", "Bare ground kept around the board and the gifts."), s.ClearMargin, 0f, 1f);
        s.ClearRamp = EditorGUILayout.Slider(new GUIContent("Slope up from bare (m)", "Distance over which the snow rises to full depth beyond the bare margin."), s.ClearRamp, 0.05f, 3f);
        s.RimRamp = EditorGUILayout.Slider(new GUIContent("Taper at island rim (m)"), s.RimRamp, 0.1f, 5f);

        bool shapeChanged = EditorGUI.EndChangeCheck();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Filling back in", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        s.RefillSeconds = EditorGUILayout.Slider(new GUIContent("Seconds to refill a 15 cm dent", "Deeper dents take proportionally longer."), s.RefillSeconds, 2f, 600f);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Footprints", EditorStyles.boldLabel);
        s.EdgeSoftness = Centimetres("Edge softness", "How far the edge of a footprint is smoothed. Higher hides the jagged steps but makes prints mushier. Applies straight away.", s.EdgeSoftness, 1f, 15f);
        bool refillChanged = EditorGUI.EndChangeCheck();

        if (shapeChanged || refillChanged) BakeSnowHeightMap.SaveSettings();
        if (refillChanged && snow != null) BakeSnowHeightMap.ApplyRefillTime(snow);

        EditorGUILayout.Space();
        float lowest = Mathf.Max(s.BaseDepth - s.RollAmount - s.RippleAmount, 0f);
        float highest = Mathf.Min(s.BaseDepth + s.RollAmount + s.RippleAmount + s.DriftAmount + s.TrunkPile, s.MaxHeight);
        EditorGUILayout.HelpBox("With these numbers the snow ranges from about " + (lowest * 100f).ToString("F0") + " cm in the hollows to about " + (highest * 100f).ToString("F0") + " cm at the top of a drift against a tree.", MessageType.Info);

        using (new EditorGUI.DisabledScope(snow == null || EditorApplication.isPlaying))
        {
            if (GUILayout.Button("Bake", GUILayout.Height(32)))
            {
                BakeSnowHeightMap.SaveSettings();
                lastResult = BakeSnowHeightMap.Bake(snow);
                Debug.Log("[BakeSnowHeightMap] " + lastResult);
            }
        }
        if (snow == null) EditorGUILayout.HelpBox("No DeepSnow object found in the open scene.", MessageType.Warning);
        else if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("Stop Play mode to bake.", MessageType.Warning);

        if (GUILayout.Button("Reset to defaults"))
        {
            BakeSnowHeightMap.ResetSettings();
            BakeSnowHeightMap.SaveSettings();
            if (snow != null) BakeSnowHeightMap.ApplyRefillTime(snow);
        }

        if (!string.IsNullOrEmpty(lastResult)) EditorGUILayout.HelpBox(lastResult, MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    /// <summary>A slider shown in centimetres for a value stored in metres.</summary>
    static float Centimetres(string label, string tooltip, float metres, float minCm, float maxCm)
    {
        return EditorGUILayout.Slider(new GUIContent(label + " (cm)", tooltip), metres * 100f, minCm, maxCm) / 100f;
    }
}

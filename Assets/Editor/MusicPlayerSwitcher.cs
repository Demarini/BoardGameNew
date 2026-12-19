using System.Collections.Generic;
using UdonSharp.Video;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// BoardGame > Music Player Switcher
//
// The "music player" is one of the root-level USharpVideo instances, but five inspector
// fields across two scripts have to agree on which one (see docs/music-player.md).
// This window lists every root USharpVideoPlayer in the open scene and re-points all
// five references in one click. It never touches runtime behaviour.
public class MusicPlayerSwitcher : EditorWindow
{
    const string AudioSourcesChild = "AudioSources";
    const string VolumeSliderPath = "ControlsUI/Volume/Slider";

    Vector2 scroll;

    [MenuItem("BoardGame/Music Player Switcher")]
    static void Open()
    {
        GetWindow<MusicPlayerSwitcher>("Music Player Switcher");
    }

    void OnGUI()
    {
        GameController_BoardGame controller = FindObjectOfType<GameController_BoardGame>(true);
        GameFunctions_BoardGame functions = FindObjectOfType<GameFunctions_BoardGame>(true);

        if (controller == null || functions == null)
        {
            EditorGUILayout.HelpBox("Could not find GameController_BoardGame and GameFunctions_BoardGame in the open scene.", MessageType.Error);
            return;
        }

        SerializedObject controllerSo = new SerializedObject(controller);
        SerializedObject functionsSo = new SerializedObject(functions);

        GameObject current = controllerSo.FindProperty("musicPlayerObject").objectReferenceValue as GameObject;
        GameObject intro = controllerSo.FindProperty("gameStartIntroObject").objectReferenceValue as GameObject;

        EditorGUILayout.LabelField("Root USharpVideo players in this scene", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Active: " + (current != null ? current.name : "(none)"));
        EditorGUILayout.Space();

        List<USharpVideoPlayer> players = new List<USharpVideoPlayer>(FindObjectsOfType<USharpVideoPlayer>(true));
        players.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (USharpVideoPlayer player in players)
        {
            if (player.transform.parent != null) continue; // only root instances

            GameObject root = player.gameObject;
            bool isActive = root == current;
            bool isIntro = root == intro;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            string label = root.name;
            if (isActive) label += "   [ACTIVE]";
            if (isIntro) label += "   [game-start intro]";
            EditorGUILayout.LabelField(label, isActive ? EditorStyles.boldLabel : EditorStyles.label);

            using (new EditorGUI.DisabledScope(isActive))
            {
                if (GUILayout.Button("Use as music player", GUILayout.Width(150)))
                {
                    Assign(controller, functions, root);
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndHorizontal();

            int count = player.playlist != null ? player.playlist.Length : 0;
            string first = count > 0 && player.playlist[0] != null ? player.playlist[0].Get() : "(empty)";
            EditorGUILayout.LabelField(count + " playlist entries, loop " + (player.loopPlaylist ? "on" : "off"));
            EditorGUILayout.LabelField("first: " + first, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Sets GameController.musicPlayerObject / musicPlayerVolumes / volumeSlider and " +
            "GameFunctions.musicPlayer / audioSources. All players stay inactive; runtime enables the chosen one. " +
            "Save the scene afterwards.",
            MessageType.Info);
    }

    static void Assign(GameController_BoardGame controller, GameFunctions_BoardGame functions, GameObject root)
    {
        Transform audioSources = root.transform.Find(AudioSourcesChild);
        Transform sliderTransform = root.transform.Find(VolumeSliderPath);
        Slider slider = sliderTransform != null ? sliderTransform.GetComponent<Slider>() : null;

        if (audioSources == null || slider == null)
        {
            EditorUtility.DisplayDialog("Music Player Switcher",
                "'" + root.name + "' doesn't look like a full USharpVideo prefab: expected children '" +
                AudioSourcesChild + "' and '" + VolumeSliderPath + "'. Nothing was changed.", "OK");
            return;
        }

        AudioSource[] sources = audioSources.GetComponentsInChildren<AudioSource>(true);
        if (sources.Length == 0)
        {
            EditorUtility.DisplayDialog("Music Player Switcher",
                "'" + root.name + "/" + AudioSourcesChild + "' has no AudioSource children. Nothing was changed.", "OK");
            return;
        }

        Undo.RecordObjects(new Object[] { controller, functions }, "Switch music player");

        SerializedObject controllerSo = new SerializedObject(controller);
        controllerSo.FindProperty("musicPlayerObject").objectReferenceValue = root;
        controllerSo.FindProperty("volumeSlider").objectReferenceValue = slider;
        SerializedProperty volumes = controllerSo.FindProperty("musicPlayerVolumes");
        volumes.arraySize = sources.Length;
        for (int i = 0; i < sources.Length; i++)
            volumes.GetArrayElementAtIndex(i).objectReferenceValue = sources[i].gameObject;
        controllerSo.ApplyModifiedProperties();

        SerializedObject functionsSo = new SerializedObject(functions);
        functionsSo.FindProperty("musicPlayer").objectReferenceValue = root;
        functionsSo.FindProperty("audioSources").objectReferenceValue = audioSources.gameObject;
        functionsSo.ApplyModifiedProperties();

        // Keep the serialized UdonBehaviour in step with the proxy so the change survives a build.
        UdonSharpEditorUtility.CopyProxyToUdon(controller);
        UdonSharpEditorUtility.CopyProxyToUdon(functions);

        // Runtime turns the chosen player on; every instance stays off in the saved scene.
        foreach (USharpVideoPlayer p in FindObjectsOfType<USharpVideoPlayer>(true))
        {
            if (p.transform.parent == null && p.gameObject.activeSelf)
            {
                Undo.RecordObject(p.gameObject, "Switch music player");
                p.gameObject.SetActive(false);
            }
        }

        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(functions);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[MusicPlayerSwitcher] Music player is now '" + root.name + "' (" + sources.Length + " audio sources). Save the scene.");
    }
}

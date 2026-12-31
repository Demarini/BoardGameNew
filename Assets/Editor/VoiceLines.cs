using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Wires everyone's recorded voice lines into the game.
//
// Put the recordings in Assets/BoardGame/Audio/VoiceLines, named <Person>_<Cue>, for example
// Dem_EveryoneDrink.wav. Then run BoardGame > Voice Lines > Rebuild From Folder with the game
// scene open. It fills in the voice arrays on ToggleGameAudio_BoardGame and logs who recorded
// what. Someone who only recorded some of the cues is simply left out of the others.
//
// A cue with no recordings at all keeps the clip already on its AudioSource. To keep an old
// clip in the rotation next to the new ones, copy it into the folder as e.g. Original_Drink.
public static class VoiceLines
{
    const string Folder = "Assets/BoardGame/Audio/VoiceLines";

    // The order is the cue numbers (CUE_...) in ToggleGameAudio_BoardGame. Keep them in step.
    static readonly string[] CueNames =
    {
        "ChooseSomeoneToDrink",
        "ChosenToDrink",
        "ChosenToSwap",
        "SwapHappened",
        "LeaderDrink",
        "Drink",
        "DrinkWithHost",
        "EveryoneDrink",
        "GirlsDrink",
        "GuysDrink",
        "PatriotsDrink",
        "CommiesDrink",
        "SendBackToStart",
        "SwapWithFirst",
        "SwapWithLast",
        "RollAgain",
        "DrinkWhatYouRoll",
        "Immune",
        "MissTurn",
        "ChooseSomeoneToSwap",
    };

    // Other names a recording may use for a cue (file name part, cue name).
    static readonly string[,] Aliases =
    {
        { "ChooseSomeone", "ChooseSomeoneToDrink" },
        { "SwapOccurred", "SwapHappened" },
        { "Chosen", "ChosenToDrink" },
        { "Swapped", "ChosenToSwap" },
        { "SentBackToStart", "SendBackToStart" },
        { "EverybodyDrink", "EveryoneDrink" },
    };

    const int MaxVoices = 31; // ToggleGameAudio_BoardGame.MAX_VOICES

    [MenuItem("BoardGame/Voice Lines/Rebuild From Folder")]
    static void Rebuild()
    {
        if (CueNames.Length != ToggleGameAudio_BoardGame.CUE_COUNT)
        {
            Debug.LogError("[VoiceLines] The cue list here does not match ToggleGameAudio_BoardGame.CUE_COUNT.");
            return;
        }

        ToggleGameAudio_BoardGame audio = UnityEngine.Object.FindObjectOfType<ToggleGameAudio_BoardGame>(true);
        if (audio == null)
        {
            Debug.LogError("[VoiceLines] No ToggleGameAudio_BoardGame in the open scene.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/BoardGame/Audio", "VoiceLines");
        }

        // person -> clip per cue
        SortedDictionary<string, AudioClip[]> byPerson =
            new SortedDictionary<string, AudioClip[]>(StringComparer.OrdinalIgnoreCase);
        List<string> skipped = new List<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);

            int split = name.LastIndexOf('_');
            int cue = split > 0 ? FindCue(name.Substring(split + 1)) : -1;
            if (cue < 0)
            {
                skipped.Add(name);
                continue;
            }
            string person = name.Substring(0, split).Trim();

            ApplyImportSettings(path);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;

            if (!byPerson.TryGetValue(person, out AudioClip[] clips))
            {
                clips = new AudioClip[CueNames.Length];
                byPerson.Add(person, clips);
            }
            if (clips[cue] != null) skipped.Add(name + " (" + person + " already has a " + CueNames[cue] + ")");
            else clips[cue] = clip;
        }

        List<string> people = new List<string>(byPerson.Keys);
        if (people.Count > MaxVoices)
        {
            Debug.LogError("[VoiceLines] " + people.Count + " people recorded, but only " + MaxVoices
                           + " are supported. Nothing was changed.");
            return;
        }

        AudioClip[] flat = new AudioClip[CueNames.Length * people.Count];
        for (int v = 0; v < people.Count; v++)
        {
            AudioClip[] clips = byPerson[people[v]];
            for (int c = 0; c < CueNames.Length; c++) flat[c * people.Count + v] = clips[c];
        }

        Undo.RecordObject(audio, "Rebuild voice lines");
        audio.voiceNames = people.ToArray();
        audio.voiceClips = flat;
        UdonSharpEditorUtility.CopyProxyToUdon(audio);
        EditorUtility.SetDirty(audio);
        EditorSceneManager.MarkSceneDirty(audio.gameObject.scene);

        StringBuilder report = new StringBuilder();
        report.AppendLine("[VoiceLines] " + people.Count + " people, " + CountClips(flat) + " clips. Save the scene to keep this.");
        for (int c = 0; c < CueNames.Length; c++)
        {
            List<string> who = new List<string>();
            for (int v = 0; v < people.Count; v++)
            {
                if (flat[c * people.Count + v] != null) who.Add(people[v]);
            }
            report.AppendLine("  " + CueNames[c] + ": "
                              + (who.Count == 0 ? "nobody (keeps its current clip)" : string.Join(", ", who)));
        }
        if (skipped.Count > 0)
        {
            report.AppendLine("  NOT USED (name is not <Person>_<Cue>, or a duplicate): " + string.Join(", ", skipped));
        }
        Debug.Log(report.ToString());
    }

    static int FindCue(string text)
    {
        text = text.Trim();
        for (int i = 0; i < Aliases.GetLength(0); i++)
        {
            if (string.Equals(text, Aliases[i, 0], StringComparison.OrdinalIgnoreCase)) text = Aliases[i, 1];
        }
        for (int c = 0; c < CueNames.Length; c++)
        {
            if (string.Equals(text, CueNames[c], StringComparison.OrdinalIgnoreCase)) return c;
        }
        return -1;
    }

    static int CountClips(AudioClip[] clips)
    {
        int n = 0;
        foreach (AudioClip clip in clips) if (clip != null) n++;
        return n;
    }

    // Short spoken lines: mono and compressed, so a hundred of them stay small in the world.
    static void ApplyImportSettings(string path)
    {
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        bool changed = false;

        if (!importer.forceToMono)
        {
            importer.forceToMono = true;
            changed = true;
        }
        if (settings.loadType != AudioClipLoadType.DecompressOnLoad
            || settings.compressionFormat != AudioCompressionFormat.Vorbis
            || !Mathf.Approximately(settings.quality, 0.6f))
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
            changed = true;
        }

        if (changed) importer.SaveAndReimport();
    }
}

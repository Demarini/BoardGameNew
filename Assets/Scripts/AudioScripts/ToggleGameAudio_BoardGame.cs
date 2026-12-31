
using System;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

public class ToggleGameAudio_BoardGame : UdonSharpBehaviour
{
    [SerializeField] GameVariables_BoardGame gameVariables;
    [SerializeField] PlayerList_BoardGame playerLists;

    public GameObject ChooseSomeoneToDrink;
    public GameObject ChosenToDrink; // played to the player who was picked ("you've been chosen to drink")
    public GameObject ChosenToSwap;  // played to the player who was picked for a choose-swap ("you got swapped")
    public GameObject SwapHappened;  // played to everyone else when a choose-swap resolves
    public GameObject LeaderDrink;   // played to the leader knocked back on a leader-move-back-and-drink space
    public GameObject Drink;
    public GameObject DrinkWithHost;
    public GameObject EveryoneDrink;
    public GameObject GirlsDrink;
    public GameObject GuysDrink;
    public GameObject PatriotsDrink;
    public GameObject CommiesDrink;
    public GameObject SendBackToStart;
    public GameObject SwapWithFirst;
    public GameObject SwapWithLast;
    public GameObject RollAgain;
    public GameObject DrinkWhatYouRoll;
    public GameObject Immune;
    public GameObject MissTurn;

    public GameObject idleAudio;

    // ---- Recorded voice lines ---------------------------------------------------------------
    // Each cue can have one recording per person ("voice"). A cue with no recordings keeps the
    // clip already on its AudioSource, so nothing changes until recordings are added.
    //
    // Every cue has a "bag" of the voices not yet used this round: a voice is taken out when it
    // plays, and the bag refills when it is empty, so nobody repeats until everyone has had a go.
    //  - Cues everyone hears: the owner of GameVariables picks, and the bag and the pick are
    //    synced there (voiceBag / voicePick) so every client plays the same person.
    //  - Cues only one player hears: that player's client keeps its own bag, so each player
    //    works through every voice whatever the other players have heard.
    //
    // The cue numbers are the order of the names in Assets/Editor/VoiceLines.cs, which fills in
    // the two arrays below. Keep the two files in step.
    public const int CUE_COUNT = 20; // also the size of voiceBag / voicePick in GameVariables
    const int CUE_CHOOSE_SOMEONE_TO_DRINK = 0;
    const int CUE_CHOSEN_TO_DRINK = 1;
    const int CUE_CHOSEN_TO_SWAP = 2;
    const int CUE_SWAP_HAPPENED = 3;
    const int CUE_LEADER_DRINK = 4;
    const int CUE_DRINK = 5;
    const int CUE_DRINK_WITH_HOST = 6;
    const int CUE_EVERYONE_DRINK = 7;
    const int CUE_GIRLS_DRINK = 8;
    const int CUE_GUYS_DRINK = 9;
    const int CUE_PATRIOTS_DRINK = 10;
    const int CUE_COMMIES_DRINK = 11;
    const int CUE_SEND_BACK_TO_START = 12;
    const int CUE_SWAP_WITH_FIRST = 13;
    const int CUE_SWAP_WITH_LAST = 14;
    const int CUE_ROLL_AGAIN = 15;
    const int CUE_DRINK_WHAT_YOU_ROLL = 16;
    const int CUE_IMMUNE = 17;
    const int CUE_MISS_TURN = 18;
    const int CUE_CHOOSE_SOMEONE_TO_SWAP = 19; // played by PlayerChoiceMenu, see PlayChooserCue

    const int MAX_VOICES = 31; // a bag is the bits of one int

    [Header("Voice lines (filled in by BoardGame > Voice Lines > Rebuild From Folder)")]
    [Tooltip("The people who recorded lines.")]
    public string[] voiceNames = new string[0];
    [Tooltip("Clip for cue c and voice v is at c * voiceNames.Length + v. Empty = not recorded.")]
    public AudioClip[] voiceClips = new AudioClip[0];

    int[] localBag;          // bags for the cues only this player hears
    int[] localPick;         // last voice played for those cues, plus one (0 = none yet)
    int[] globalPickedAt;    // counter value each shared cue was last picked for
    AudioSource[] cueSources;
    bool voicesReady;

    public void ToggleAudio()
    {
        UpdateSharedVoicePicks();

        if (!gameVariables.hasLoadedForFirstTime)
        {
            gameVariables.hasLoadedForFirstTime = true;
            gameVariables.tmpToggleChooseSomeoneToDrink = gameVariables.ToggleChooseSomeoneToDrink;
            gameVariables.tmpToggleDrink = gameVariables.ToggleDrink;
            gameVariables.tmpToggleDrinkWithHost = gameVariables.ToggleDrinkWithHost;
            gameVariables.tmpToggleEveryoneDrink = gameVariables.ToggleEveryoneDrink;
            gameVariables.tmpToggleGirlsDrink = gameVariables.ToggleGirlsDrink;
            gameVariables.tmpToggleGuysDrink = gameVariables.ToggleGuysDrink;
            gameVariables.tmpTogglePatriotsDrink = gameVariables.TogglePatriotsDrink;
            gameVariables.tmpToggleCommiesDrink = gameVariables.ToggleCommiesDrink;
            gameVariables.tmpToggleSendBackToStart = gameVariables.ToggleSendBackToStart;
            gameVariables.tmpToggleSwapWithFirst = gameVariables.ToggleSwapWithFirst;
            gameVariables.tmpToggleSwapWithLast = gameVariables.ToggleSwapWithLast;
            gameVariables.tmpToggleRollAgain = gameVariables.ToggleRollAgain;
            gameVariables.tmpToggleImmune = gameVariables.ToggleImmune;
            gameVariables.tmpToggleDrinkWhatYouRoll = gameVariables.ToggleDrinkWhatYouRoll;
            gameVariables.tmpToggleMissTurn = gameVariables.ToggleMissTurn;
            gameVariables.tmpToggleLeaderDrink = gameVariables.ToggleLeaderDrink;
            gameVariables.tmpToggleChosenDrink = gameVariables.ToggleChosenDrink;
            gameVariables.tmpToggleChosenSwap = gameVariables.ToggleChosenSwap;
            gameVariables.tmpToggleSwapHappened = gameVariables.ToggleSwapHappened;
        }
        else
        {
            bool isPlayerInGame = false;
            for (int i = 0; i < playerLists.playersInGameDataList.Count; i++)
            {
                if(Networking.LocalPlayer.playerId == Convert.ToInt32(playerLists.playersInGameDataList[i].ToString()))
                {
                    if(playerLists.playerStatusInGameDataList[i] == 0)
                    {
                        isPlayerInGame = true;
                    }
                }
            }
            if (!isPlayerInGame)
            {
                gameVariables.tmpToggleChooseSomeoneToDrink = gameVariables.ToggleChooseSomeoneToDrink;
                gameVariables.tmpToggleDrink = gameVariables.ToggleDrink;
                gameVariables.tmpToggleDrinkWithHost = gameVariables.ToggleDrinkWithHost;
                gameVariables.tmpToggleEveryoneDrink = gameVariables.ToggleEveryoneDrink;
                gameVariables.tmpToggleGirlsDrink = gameVariables.ToggleGirlsDrink;
                gameVariables.tmpToggleGuysDrink = gameVariables.ToggleGuysDrink;
                gameVariables.tmpTogglePatriotsDrink = gameVariables.TogglePatriotsDrink;
                gameVariables.tmpToggleCommiesDrink = gameVariables.ToggleCommiesDrink;
                gameVariables.tmpToggleSwapWithFirst = gameVariables.ToggleSwapWithFirst;
                gameVariables.tmpToggleSwapWithLast = gameVariables.ToggleSwapWithLast;
                gameVariables.tmpToggleRollAgain = gameVariables.ToggleRollAgain;
                gameVariables.tmpToggleImmune = gameVariables.ToggleImmune;
                gameVariables.tmpToggleDrinkWhatYouRoll = gameVariables.ToggleDrinkWhatYouRoll;
                gameVariables.tmpToggleMissTurn = gameVariables.ToggleMissTurn;
                gameVariables.tmpToggleLeaderDrink = gameVariables.ToggleLeaderDrink;
                gameVariables.tmpToggleChosenDrink = gameVariables.ToggleChosenDrink;
                gameVariables.tmpToggleChosenSwap = gameVariables.ToggleChosenSwap;
                gameVariables.tmpToggleSwapHappened = gameVariables.ToggleSwapHappened;
                return;
            }
            else if (gameVariables.tmpSwapWithFirstIncrement != gameVariables.SwapWithFirstIncrement)
            {
                PlayCue(SwapWithFirst, CUE_SWAP_WITH_FIRST, true);
            }
            else if(gameVariables.tmpSwapWithLastIncrement != gameVariables.SwapWithLastIncrement)
            {
                PlayCue(SwapWithLast, CUE_SWAP_WITH_LAST, true);
            }
            // Choose-swap resolve: both toggles bump in the same write, and this chain is
            // exclusive per client -- so the swapped target's personal cue is checked FIRST
            // (they hear only that), and everyone else falls through to the global cue.
            else if (gameVariables.tmpToggleChosenSwap != gameVariables.ToggleChosenSwap
                     && gameVariables.ChosenSwapPlayerIndex == playerLists.selfIndex)
            {
                PlayCue(ChosenToSwap, CUE_CHOSEN_TO_SWAP, false);
            }
            else if (gameVariables.tmpToggleSwapHappened != gameVariables.ToggleSwapHappened)
            {
                PlayCue(SwapHappened, CUE_SWAP_HAPPENED, true);
            }
            else if (gameVariables.tmpToggleChooseSomeoneToDrink != gameVariables.ToggleChooseSomeoneToDrink)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(ChooseSomeoneToDrink, CUE_CHOOSE_SOMEONE_TO_DRINK, false);
                }
            }
            else if (gameVariables.tmpToggleDrink != gameVariables.ToggleDrink)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(Drink, CUE_DRINK, false);
                }
            }
            else if (gameVariables.tmpToggleDrinkWithHost != gameVariables.ToggleDrinkWithHost)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(DrinkWithHost, CUE_DRINK_WITH_HOST, false);
                }
            }
            else if (gameVariables.tmpToggleEveryoneDrink != gameVariables.ToggleEveryoneDrink)
            {
                PlayCue(EveryoneDrink, CUE_EVERYONE_DRINK, true);
            }
            else if (gameVariables.tmpToggleGirlsDrink != gameVariables.ToggleGirlsDrink)
            {
                PlayCue(GirlsDrink, CUE_GIRLS_DRINK, true);
            }
            else if (gameVariables.tmpToggleGuysDrink != gameVariables.ToggleGuysDrink)
            {
                PlayCue(GuysDrink, CUE_GUYS_DRINK, true);
            }
            else if (gameVariables.tmpTogglePatriotsDrink != gameVariables.TogglePatriotsDrink)
            {
                PlayCue(PatriotsDrink, CUE_PATRIOTS_DRINK, true);
            }
            else if (gameVariables.tmpToggleCommiesDrink != gameVariables.ToggleCommiesDrink)
            {
                PlayCue(CommiesDrink, CUE_COMMIES_DRINK, true);
            }
            else if (gameVariables.tmpToggleSendBackToStart != gameVariables.ToggleSendBackToStart)
            {
                PlayCue(SendBackToStart, CUE_SEND_BACK_TO_START, true);
            }
            //if(gameVariables.tmpToggleSwapWithFirst != gameVariables.ToggleSwapWithFirst)
            //{
            //    ToggleGameObject(SwapWithFirst);
            //}
            //if (gameVariables.tmpToggleSwapWithLast != gameVariables.ToggleSwapWithLast)
            //{
            //    ToggleGameObject(SwapWithLast);
            //}
            else if (gameVariables.tmpToggleRollAgain != gameVariables.ToggleRollAgain)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(RollAgain, CUE_ROLL_AGAIN, false);
                }
            }
            else if (gameVariables.tmpToggleImmune != gameVariables.ToggleImmune)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(Immune, CUE_IMMUNE, false);
                }
            }
            else if (gameVariables.tmpToggleDrinkWhatYouRoll != gameVariables.ToggleDrinkWhatYouRoll)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(DrinkWhatYouRoll, CUE_DRINK_WHAT_YOU_ROLL, false);
                }
            }
            else if (gameVariables.tmpToggleMissTurn != gameVariables.ToggleMissTurn)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(MissTurn, CUE_MISS_TURN, false);
                }
            }
            else if (gameVariables.tmpToggleLeaderDrink != gameVariables.ToggleLeaderDrink)
            {
                if (gameVariables.LeaderDrinkPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(LeaderDrink, CUE_LEADER_DRINK, false);
                }
            }
            else if (gameVariables.tmpToggleChosenDrink != gameVariables.ToggleChosenDrink)
            {
                if (gameVariables.ChosenDrinkPlayerIndex == playerLists.selfIndex)
                {
                    PlayCue(ChosenToDrink, CUE_CHOSEN_TO_DRINK, false);
                }
            }
            gameVariables.tmpToggleChosenDrink = gameVariables.ToggleChosenDrink;
            gameVariables.tmpToggleChooseSomeoneToDrink = gameVariables.ToggleChooseSomeoneToDrink;
            gameVariables.tmpToggleDrink = gameVariables.ToggleDrink;
            gameVariables.tmpToggleDrinkWithHost = gameVariables.ToggleDrinkWithHost;
            gameVariables.tmpToggleEveryoneDrink = gameVariables.ToggleEveryoneDrink;
            gameVariables.tmpToggleGirlsDrink = gameVariables.ToggleGirlsDrink;
            gameVariables.tmpToggleGuysDrink = gameVariables.ToggleGuysDrink;
            gameVariables.tmpTogglePatriotsDrink = gameVariables.TogglePatriotsDrink;
            gameVariables.tmpToggleCommiesDrink = gameVariables.ToggleCommiesDrink;
            gameVariables.tmpToggleSendBackToStart = gameVariables.ToggleSendBackToStart;
            gameVariables.tmpToggleSwapWithFirst = gameVariables.ToggleSwapWithFirst;
            gameVariables.tmpToggleSwapWithLast = gameVariables.ToggleSwapWithLast;
            gameVariables.tmpToggleRollAgain = gameVariables.ToggleRollAgain;
            gameVariables.tmpToggleImmune = gameVariables.ToggleImmune;
            gameVariables.tmpToggleDrinkWhatYouRoll = gameVariables.ToggleDrinkWhatYouRoll;
            gameVariables.tmpToggleMissTurn = gameVariables.ToggleMissTurn;
            gameVariables.tmpToggleLeaderDrink = gameVariables.ToggleLeaderDrink;
            gameVariables.tmpSwapWithFirstIncrement = gameVariables.SwapWithFirstIncrement;
            gameVariables.tmpSwapWithLastIncrement = gameVariables.SwapWithLastIncrement;
            gameVariables.tmpToggleChosenSwap = gameVariables.ToggleChosenSwap;
            gameVariables.tmpToggleSwapHappened = gameVariables.ToggleSwapHappened;
        }
    }
    public void ToggleIdleAudioOn()
    {
        idleAudio.SetActive(true);
    }
    public void ToggleIdleAudioOff()
    {
        idleAudio.SetActive(false);
    }
    public void ToggleSwapLastAudio()
    {
        PlayCue(SwapWithLast, CUE_SWAP_WITH_LAST, true);
    }
    public void ToggleSwapFirstAudio()
    {
        // Plays the swap-with-last object, as it always has.
        PlayCue(SwapWithLast, CUE_SWAP_WITH_LAST, true);
    }

    // Called by PlayerChoiceMenu on the chooser's own client when the choose-a-player menu
    // opens: the "choose someone to drink" or "choose someone to swap with" prompt.
    public void PlayChooserCue(GameObject cueObject, bool isSwap)
    {
        PlayCue(cueObject, isSwap ? CUE_CHOOSE_SOMEONE_TO_SWAP : CUE_CHOOSE_SOMEONE_TO_DRINK, false);
    }

    // ---- Voice lines ------------------------------------------------------------------------

    void EnsureVoicesReady()
    {
        if (voicesReady) return;
        voicesReady = true;
        localBag = new int[CUE_COUNT];
        localPick = new int[CUE_COUNT];
        globalPickedAt = new int[CUE_COUNT];
        cueSources = new AudioSource[CUE_COUNT];
    }

    // The synced counter that fires a cue everyone hears; -1 for a cue only one player hears.
    int SharedCueCounter(int cue)
    {
        if (cue == CUE_SWAP_HAPPENED) return gameVariables.ToggleSwapHappened;
        if (cue == CUE_EVERYONE_DRINK) return gameVariables.ToggleEveryoneDrink;
        if (cue == CUE_GIRLS_DRINK) return gameVariables.ToggleGirlsDrink;
        if (cue == CUE_GUYS_DRINK) return gameVariables.ToggleGuysDrink;
        if (cue == CUE_PATRIOTS_DRINK) return gameVariables.TogglePatriotsDrink;
        if (cue == CUE_COMMIES_DRINK) return gameVariables.ToggleCommiesDrink;
        if (cue == CUE_SEND_BACK_TO_START) return gameVariables.ToggleSendBackToStart;
        if (cue == CUE_SWAP_WITH_FIRST) return gameVariables.SwapWithFirstIncrement;
        if (cue == CUE_SWAP_WITH_LAST) return gameVariables.SwapWithLastIncrement;
        return -1;
    }

    // Runs at the top of ToggleAudio. On the owner of GameVariables that is inside
    // OnPreSerialization, so a pick made here goes out in the same message as the counter that
    // fires the cue. It is separate from the play chain below on purpose: the owner must pick
    // even when it is not in the game and plays nothing itself.
    // Everyone else only notes the counters, so that a client that becomes the owner later
    // does not pick again for cues that have already played.
    void UpdateSharedVoicePicks()
    {
        EnsureVoicesReady();
        bool isOwner = Networking.IsOwner(gameVariables.gameObject);
        for (int cue = 0; cue < CUE_COUNT; cue++)
        {
            int counter = SharedCueCounter(cue);
            if (counter < 0 || counter == globalPickedAt[cue]) continue;
            globalPickedAt[cue] = counter;
            if (isOwner) PickVoice(cue, gameVariables.voiceBag, gameVariables.voicePick);
        }
    }

    AudioClip GetVoiceClip(int cue, int voice)
    {
        if (voice < 0 || voiceNames == null || voiceClips == null) return null;
        if (voice >= voiceNames.Length) return null;
        int index = cue * voiceNames.Length + voice;
        if (index >= voiceClips.Length) return null;
        return voiceClips[index];
    }

    // Takes a random voice out of the cue's bag and returns it, or -1 if nobody recorded the cue.
    // bags[cue] has one bit per voice still to play this round; picks[cue] is the last voice
    // played plus one. People who did not record this cue are never in its bag.
    int PickVoice(int cue, int[] bags, int[] picks)
    {
        if (bags == null || picks == null || cue >= bags.Length || cue >= picks.Length) return -1;
        if (voiceNames == null) return -1;

        int voiceCount = voiceNames.Length;
        if (voiceCount > MAX_VOICES) voiceCount = MAX_VOICES;

        int available = 0;
        int availableCount = 0;
        for (int v = 0; v < voiceCount; v++)
        {
            if (GetVoiceClip(cue, v) != null)
            {
                available |= 1 << v;
                availableCount++;
            }
        }
        if (availableCount == 0) return -1;

        int bag = bags[cue] & available;
        int candidates = bag;
        if (bag == 0)
        {
            // New round. Whoever ended the last round may not also start this one.
            bag = available;
            candidates = bag;
            int last = picks[cue] - 1;
            if (availableCount > 1 && last >= 0 && last < voiceCount)
            {
                candidates = bag & ~(1 << last);
            }
        }

        int candidateCount = 0;
        for (int v = 0; v < voiceCount; v++)
        {
            if ((candidates & (1 << v)) != 0) candidateCount++;
        }

        int skip = UnityEngine.Random.Range(0, candidateCount);
        int chosen = -1;
        for (int v = 0; v < voiceCount; v++)
        {
            if ((candidates & (1 << v)) == 0) continue;
            if (skip == 0)
            {
                chosen = v;
                break;
            }
            skip--;
        }
        if (chosen < 0) return -1;

        bags[cue] = bag & ~(1 << chosen);
        picks[cue] = chosen + 1;
        return chosen;
    }

    // Plays a cue by switching its object off and on (its AudioSource plays on awake), first
    // putting the chosen person's recording on it if there is one.
    void PlayCue(GameObject cueObject, int cue, bool everyoneHears)
    {
        if (cueObject == null) return;
        EnsureVoicesReady();

        int voice = -1;
        if (everyoneHears)
        {
            int[] picks = gameVariables.voicePick;
            if (picks != null && cue < picks.Length) voice = picks[cue] - 1;
        }
        else
        {
            voice = PickVoice(cue, localBag, localPick);
        }

        AudioClip clip = GetVoiceClip(cue, voice);
        if (clip != null)
        {
            if (cueSources[cue] == null)
            {
                cueSources[cue] = cueObject.GetComponent<AudioSource>();
                if (cueSources[cue] == null) cueSources[cue] = cueObject.GetComponentInChildren<AudioSource>(true);
            }
            if (cueSources[cue] != null) cueSources[cue].clip = clip;
        }

        cueObject.SetActive(false);
        cueObject.SetActive(true);
    }
}

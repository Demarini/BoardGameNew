
using System;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Data;
using VRC.SDKBase;
using VRC.Udon;

public class GameController_BoardGame : UdonSharpBehaviour
{
    [SerializeField] PlayerList_BoardGame playerLists;
    [SerializeField] GameVariables_BoardGame gameVariables;
    [SerializeField] RollDiceHelper_BoardGame rollDiceHelper;
    [SerializeField] UpdateSpaces updateSpaces;
    [SerializeField] UpdatePlayerCamerasOnSpace_BoardGame updatePlayerCamerasOnSpace;
    [SerializeField] ToggleGameAudio_BoardGame toggleGameAudio;
    [SerializeField] SpacePopupHUD spacePopupHUD;
    [SerializeField] RollTimerBar rollTimerBar;
    [SerializeField] PlayerChoiceMenu playerChoiceMenu;
    [SerializeField] PlayerChoiceRelay playerChoiceRelay;
    [SerializeField] GameObject musicPlayerObject;
    [SerializeField] GameObject[] musicPlayerVolumes;
    public Slider volumeSlider;
    float previousVolumeValue = 0f;

    public GameObject boardGameSpaceSettings;

    public GameObject diceObjectInteract;

    [Header("Game start intro (national anthem, etc.)")]
    [Tooltip("Optional GameObject enabled for every client when the game starts, then disabled after 'Game Start Intro Seconds'. Leave empty to skip. Handle animation/audio on the object itself.")]
    [SerializeField] GameObject gameStartIntroObject;
    [Tooltip("How long the intro GameObject stays enabled after the game starts, in seconds. Set this longer than the anthem video so trailing effects (smoke, etc.) linger past the video.")]
    [SerializeField] float gameStartIntroSeconds = 10f;
    [Tooltip("Optional: drives the intro animation synced to the video. Its animation is stopped by THIS timer, not by the video ending.")]
    [SerializeField] IntroVideoSync introVideoSync;
    // True while the start intro is playing; blocks dice rolling/clicking until it ends.
    bool gameStartIntroActive = false;

    public Text currentPlayerText;

    bool hasNotRolled = false;
    public float hasNotRolledTimer = 0;

    [Tooltip("TESTING ONLY: when checked, the master is moved to the front of the turn order after the shuffle, so the host always rolls first.")]
    [SerializeField] bool masterRollsFirst = false;

    // The dice interact is saved ACTIVE in the scene, and nothing used to turn it off at world
    // load -- so on the FIRST game of a session, player 0 could click the dice immediately at
    // game start, before the 7s dice timer legitimizes their turn (rolling early, then getting
    // re-prompted when the timer expired -- mid-choice if they landed on a choose space).
    // Every enable goes through CheckToUpdateDiceClickerInteract, so off-at-load is always safe.
    void Start()
    {
        DisableDiceObjectInteract();
    }
    public void EndGame()
    {
        gameVariables.GameStarted = false;
        gameVariables.GameEnded = true;
        playerLists.playersInGameDataList.Clear();
        playerLists.playerStatusInGameDataList.Clear();
        playerLists.playerNamesInGameDataList.Clear();
        gameVariables.missedTurnDataList.Clear();
        gameVariables.playerSpaceDataList.Clear();
        gameVariables.ReceivedGameStartedValues = false;
        playerLists.ReceivedGameStartedValues = false;
        gameVariables.ReceivedAllVariables = false;
        playerLists.Shuffled = false;
        gameVariables.GameStarted = false;
        gameVariables.CurrentPlayerIndex = -1;
        DisableDiceObjectInteract();
        if (introVideoSync != null) introVideoSync.StopAnimationSynced(); // stop synced intro animation if game ends early
        gameVariables.GameStartIntroPlaying = false; // clear synced intro flag if the game ends early
        DisableGameStartIntro();
        //updatePlayerCamerasOnSpace.ClearAllSpacesOfPictures();
        updateSpaces.ClearOutlineSpaces();
        gameVariables.RequestSerialization();
        playerLists.RequestSerialization();
    }
    // Master-only: kick off the intro. Sets the synced flag true (mirrored to every client via
    // GameVariables.GameStartIntroPlaying) and schedules master to end it after the intro length.
    public void StartGameStartIntroMaster()
    {
        if (gameStartIntroObject == null) return;
        // Intro disabled via duration: skip entirely. Toggling the flag with a ~0s window
        // would fire the end-of-intro dice enable at t=0, letting the first player roll
        // before the 7s dice timer -- the early-roll/re-prompt bug.
        if (gameStartIntroSeconds <= 0f) return;
        if (!Networking.LocalPlayer.isMaster) return;
        gameVariables.GameStartIntroPlaying = true;
        gameVariables.RequestSerialization();
        SendCustomEventDelayedSeconds(nameof(EndGameStartIntroMaster), gameStartIntroSeconds);
    }
    // Master-only: end the intro window. Flips the synced flag false so every client (and any
    // late joiner) disables the intro and re-enables the dice.
    public void EndGameStartIntroMaster()
    {
        if (!Networking.LocalPlayer.isMaster) return;
        // Stop the video-synced animation (smoke, etc.) BEFORE tearing down the intro object,
        // so the stop is keyed to THIS timer rather than the video's end.
        if (introVideoSync != null) introVideoSync.StopAnimationSynced();
        gameVariables.GameStartIntroPlaying = false;
        gameVariables.RequestSerialization();
    }
    // View logic, runs on every client off the synced flag. Enables the intro GameObject
    // (e.g. national anthem) and blocks the dice until the flag flips back off.
    public void EnableGameStartIntro()
    {
        if (gameStartIntroObject == null) return;
        gameStartIntroActive = true;
        gameStartIntroObject.SetActive(true);
        DisableDiceObjectInteract(); // no clicking the dice during the intro
    }
    public void DisableGameStartIntro()
    {
        gameStartIntroActive = false;
        if (gameStartIntroObject != null) gameStartIntroObject.SetActive(false);
        // Intro's over -- give the current player their dice back.
        CheckToUpdateDiceClickerInteract();
    }
    public void Update()
    {
        if (hasNotRolled)
        {
            hasNotRolledTimer = hasNotRolledTimer + Time.deltaTime;
            if(hasNotRolledTimer > 15)
            {
                toggleGameAudio.ToggleIdleAudioOn();
                hasNotRolledTimer = 0;
                hasNotRolled = false;
            }
        }
        if(gameVariables.CurrentPlayerIndex >= 0 && gameVariables.GameStarted && playerLists.playerNamesInGameDataList.Count > 0)
        {
            //Debug.Log("Current Player Index: " + gameVariables.CurrentPlayerIndex.ToString());
            currentPlayerText.text = playerLists.playerNamesInGameDataList[gameVariables.CurrentPlayerIndex].String;
        }
    }
    public void StartGame()
    {
        //Debug.Log("Start Game");
        if (Networking.LocalPlayer.isMaster)
        {
            if (!gameVariables.GameStarted)
            {
                DataList tempList = Shuffle(playerLists.playersInGameDataList);
                playerLists.playersInGameDataList = tempList;
                if (masterRollsFirst)
                {
                    // TESTING ONLY: swap the master to slot 0 post-shuffle. Runs before the
                    // status/name lists are built below, so those stay aligned.
                    for (int i = 0; i < playerLists.playersInGameDataList.Count; i++)
                    {
                        if (Convert.ToInt32(playerLists.playersInGameDataList[i].ToString()) == Networking.LocalPlayer.playerId)
                        {
                            DataToken masterToken = playerLists.playersInGameDataList[i];
                            playerLists.playersInGameDataList[i] = playerLists.playersInGameDataList[0];
                            playerLists.playersInGameDataList[0] = masterToken;
                            break;
                        }
                    }
                }
                for (int i = 0; i < playerLists.playersInGameDataList.Count; i++)
                {
                    playerLists.playerStatusInGameDataList.Add((int)PlayerInGameStatus.Connected);
                    playerLists.playerNamesInGameDataList.Add(VRCPlayerApi.GetPlayerById(Convert.ToInt32(playerLists.playersInGameDataList[i].ToString())).displayName);
                    gameVariables.missedTurnDataList.Add(false);
                    gameVariables.playerSpaceDataList.Add(0);
                }
                gameVariables.ReceivedGameStartedValues = true;
                playerLists.ReceivedGameStartedValues = true;
                gameVariables.ReceivedAllVariables = true;
                playerLists.Shuffled = true;
                gameVariables.GameStarted = true;
                gameVariables.GameEnded = false;
                gameVariables.CurrentPlayerIndex = 0;
                playerLists.GetSelfIndex();
                AssignChoiceRelayOwner();
                gameVariables.PlayerUpdateBoard++;
                gameVariables.TakePicture++;
                updatePlayerCamerasOnSpace.UpdateCameraCountOnSpaces();
                gameVariables.gameLogDataList.Clear();
                gameVariables.LogEvent("Game started!");
                StartGameStartIntroMaster(); // anthem + dice block, master-driven & synced
                playerLists.RequestSerialization();
                gameVariables.RequestSerialization();
            }
        }
    }
    public void DetectPlayerForIncrement()
    {
        if (gameVariables.CurrentPlayerIndex == playerLists.playersInGameDataList.Count - 1)
        {
            Debug.Log("Setting Index 0");
            gameVariables.CurrentPlayerIndex = 0;
        }
        else
        {
            gameVariables.CurrentPlayerIndex++;
            Debug.Log("Setting Index: " + gameVariables.CurrentPlayerIndex.ToString());
        }
    }
    public void SamePlayerRollAgain()
    {
        Debug.Log("Roll Again");
        gameVariables.PreviousPlayerIndex = gameVariables.CurrentPlayerIndex;
        if (gameVariables.missedTurnDataList[gameVariables.CurrentPlayerIndex].Boolean)
        {
            //Debug.Log("Current Player Missed Turn While On Roll Again, Kind of Wild: " + gameVariables.CurrentPlayerIndex.ToString());
            gameVariables.missedTurnDataList[gameVariables.CurrentPlayerIndex] = false;
            NextPlayer();
        }
        else
        {
            gameVariables.SamePlayer++;
        }
        AssignChoiceRelayOwner();
        gameVariables.PlayerUpdateBoard++;
        gameVariables.RequestSerialization();
    }
    public void NextPlayer()
    {
        //increment player
        Debug.Log("Enter Next Player Function");
        gameVariables.PreviousPlayerIndex = gameVariables.CurrentPlayerIndex;
        DetectPlayerForIncrement();
        while (Convert.ToInt32(playerLists.playerStatusInGameDataList[gameVariables.CurrentPlayerIndex].ToString()) > 0)
        {
            Debug.Log("Current Player is Disconnected Or Left Game: " + gameVariables.CurrentPlayerIndex.ToString());
            DetectPlayerForIncrement();
        }
        //loop until we find a player that isn't missing a turn, this also clears out missed turns in the case that there's all missed turns + disconnected or left players.
        while (gameVariables.missedTurnDataList[gameVariables.CurrentPlayerIndex].Boolean)
        {
            Debug.Log("Current Player Missed Turn: " + gameVariables.CurrentPlayerIndex.ToString());
            gameVariables.missedTurnDataList[gameVariables.CurrentPlayerIndex] = false;
            DetectPlayerForIncrement();
        }
        while (Convert.ToInt32(playerLists.playerStatusInGameDataList[gameVariables.CurrentPlayerIndex].ToString()) > 0)
        {
            Debug.Log("Current Player is Disconnected Or Left Game: " + gameVariables.CurrentPlayerIndex.ToString());
            DetectPlayerForIncrement();
        }
        if (gameVariables.CurrentPlayerIndex == gameVariables.PreviousPlayerIndex)
        {
            Debug.Log("Roll Again Somehow");
            SamePlayerRollAgain();
        }
        else
        {
            Debug.Log("Incrementing Player Update Board");
            AssignChoiceRelayOwner();
            gameVariables.PlayerUpdateBoard++;
            gameVariables.RequestSerialization();
        }
    }
    public void RollDice()
    {
        if (gameStartIntroActive) return; // intro (anthem) still playing -- no rolling yet
        if(Networking.LocalPlayer.playerId == playerLists.playersInGameDataList[gameVariables.CurrentPlayerIndex])
        {
            //Debug.Log("Validated User - Can Roll Dice. Sending to Master");
            hasNotRolled = false;
            hasNotRolledTimer = 0;
            if (spacePopupHUD != null) spacePopupHUD.DismissPopup();
            if (rollTimerBar != null) rollTimerBar.StopRollTimer();
            SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.Owner, "RollDiceMaster");
        }
    }
    public void RollDiceMaster()
    {
        //Debug.Log("Received Roll Dice Master");
        rollDiceHelper.RollDiceMaster();
    }
    private DataList Shuffle(DataList list)
    {
        DataList tempList = list.ShallowClone();
        DataList returnList = new DataList();
        for (int i = tempList.Count - 1; i >= 0; i--)
        {
            int indexToRemove = UnityEngine.Random.Range(0, tempList.Count);
            //Debug.Log("Index to Remove: " + indexToRemove.ToString());
            int value = Convert.ToInt32(tempList[indexToRemove].ToString());
            //Debug.Log("Index Value: " + value.ToString());
            tempList.Remove(value);
            returnList.Add(value);
        }
        return returnList;
    }
    public void CheckToUpdateDiceClickerInteract()
    {
        if (gameStartIntroActive)
        {
            DisableDiceObjectInteract(); // keep the dice off until the intro finishes
            return;
        }
        // A choose-a-player prompt is pending: the turn is paused and CurrentPlayerIndex still
        // points at the chooser, so a stray dice-enable here (dice-timer expiry or intro-end
        // arriving late on the first turn) would re-show "Roll the Dice!" + restart the roll
        // timer mid-choice. Resolve sets ChoosingPlayerIndex back to -1 before NextPlayer, so
        // the next turn's check passes normally.
        if (gameVariables.ChoosingPlayerIndex >= 0)
        {
            DisableDiceObjectInteract();
            return;
        }
        if (gameVariables.gameStarted && gameVariables.ReceivedGameStartedValues && playerLists.ReceivedGameStartedValues)
        {
            //Debug.Log("Checking For Dice Clicker Update");
            //Debug.Log("Local Player: " + Networking.LocalPlayer.playerId.ToString());
            //Debug.Log("Current Player: " + playerLists.playersInGameDataList[gameVariables.CurrentPlayerIndex].ToString());
            //Debug.Log("Players in Game Length: " + playerLists.playersInGameDataList.Count.ToString());
            if (Networking.LocalPlayer.playerId == playerLists.playersInGameDataList[gameVariables.CurrentPlayerIndex])
            {
                Debug.Log("Found Current Player - Setting Dice Interact to Active");
                diceObjectInteract.SetActive(true);
                hasNotRolled = true;
                if (spacePopupHUD != null) spacePopupHUD.ShowPersistentPopup("Roll the Dice!");
                if (rollTimerBar != null) rollTimerBar.StartRollTimer();
            }
            else
            {
                Debug.Log("Not Current Player - Setting Dice Interact to Disabled");
                Debug.Log("Current Index: " + gameVariables.CurrentPlayerIndex.ToString());
                Debug.Log("Current Player Number: " + playerLists.playersInGameDataList[gameVariables.CurrentPlayerIndex].ToString());
                DisableDiceObjectInteract();
            }
        }
    }
    public SpaceSettings GetSpace(int space)
    {
        return boardGameSpaceSettings.transform.GetChild(space).gameObject.GetComponent<SpaceSettings>();
    }
    public void ProcessAudio(SpaceSettings spaceSetting)
    {
        if(spaceSetting.EveryoneDrinkXTimes > 0)
        {
            gameVariables.ToggleEveryoneDrink++;
        }
        else if(spaceSetting.GirlsDrink)
        {
            gameVariables.ToggleGirlsDrink++;
        }
        else if (spaceSetting.GuysDrink)
        {
            gameVariables.ToggleGuysDrink++;
        }
        else if (spaceSetting.PatriotsDrink)
        {
            gameVariables.TogglePatriotsDrink++;
        }
        else if (spaceSetting.CommiesDrink)
        {
            gameVariables.ToggleCommiesDrink++;
        }
        else if (spaceSetting.DrinkWithHost)
        {
            gameVariables.ToggleDrinkWithHost++;
        }
        else if (spaceSetting.ChooseSomeoneToDrink)
        {
            gameVariables.ToggleChooseSomeoneToDrink++;
        }
        else if (spaceSetting.DrinkXTimes > 0)
        {
            gameVariables.ToggleDrink++;
        }
        else if (spaceSetting.Start)
        {
            gameVariables.ToggleSendBackToStart++;
        }
        else if (spaceSetting.SwapWithFirst)
        {
            gameVariables.ToggleSwapWithFirst++;
        }
        else if (spaceSetting.SwapWithLast)
        {
            gameVariables.ToggleSwapWithLast++;
        }
        else if (spaceSetting.RollAgain)
        {
            gameVariables.ToggleRollAgain++;
        }
        else if (spaceSetting.ImmuneFromDrinking)
        {
            gameVariables.ToggleImmune++;
        }
        else if (spaceSetting.DrinkWhatYouRoll)
        {
            gameVariables.ToggleDrinkWhatYouRoll++;
        }
        else if (spaceSetting.MissTurn)
        {
            gameVariables.ToggleMissTurn++;
        }
    }
    public void ProcessPopup(SpaceSettings spaceSetting, bool wasSentBack, int swapType, int leaderMoveBackTarget)
    {
        string playerName = playerLists.playerNamesInGameDataList[gameVariables.CurrentPlayerIndex].String;
        string msg = "";
        int target = gameVariables.CurrentPlayerIndex;

        if (wasSentBack)
        {
            msg = playerName + " sent back to start!";
            target = -1;
        }
        else if (swapType == (int)SwapWithPlayer.SwapWithFirst)
        {
            msg = playerName + " swapped with first place!";
            target = -1;
        }
        else if (swapType == (int)SwapWithPlayer.SwapWithLast)
        {
            msg = playerName + " swapped with last place!";
            target = -1;
        }
        else if (leaderMoveBackTarget >= 0)
        {
            string leaderName = playerLists.playerNamesInGameDataList[leaderMoveBackTarget].String;
            if (spaceSetting.LeaderDrinkXTimes > 0)
            {
                msg = leaderName + " got knocked back " + spaceSetting.LeaderMoveBackXSpaces + " and drinks " + spaceSetting.LeaderDrinkXTimes + "!";
            }
            else
            {
                msg = leaderName + " got knocked back " + spaceSetting.LeaderMoveBackXSpaces + "!";
            }
            target = -1;
        }
        else if (spaceSetting.EveryoneDrinkXTimes > 0)
        {
            msg = "Everyone drink " + spaceSetting.EveryoneDrinkXTimes + "!";
            target = -1;
        }
        else if (spaceSetting.GirlsDrink)
        {
            msg = "Girl avatars drink!";
            target = -1;
        }
        else if (spaceSetting.GuysDrink)
        {
            msg = "Guy avatars drink!";
            target = -1;
        }
        else if (spaceSetting.PatriotsDrink)
        {
            msg = "Patriots drink!";
            target = -1;
        }
        else if (spaceSetting.CommiesDrink)
        {
            msg = "Commies drink!";
            target = -1;
        }
        else if (spaceSetting.DrinkXTimes > 0)
        {
            msg = "Drink " + spaceSetting.DrinkXTimes + "!";
        }
        else if (spaceSetting.DrinkWithHost)
        {
            msg = "Drink with the host!";
        }
        else if (spaceSetting.ChooseSomeoneToDrink)
        {
            msg = "Choose someone to drink!";
        }
        else if (spaceSetting.DrinkWhatYouRoll)
        {
            msg = "Drink what you roll!";
        }
        else if (spaceSetting.ImmuneFromDrinking)
        {
            msg = "Immune from drinking!";
        }
        else if (spaceSetting.MissTurn)
        {
            msg = playerName + " misses a turn!";
            target = -1;
        }
        else if (spaceSetting.RollAgain)
        {
            msg = "Roll again!";
        }

        if (msg.Length > 0)
        {
            gameVariables.PopupMessage = msg;
            gameVariables.PopupTargetPlayerIndex = target;
            gameVariables.PopupExcludePlayerIndex = -1;
            gameVariables.PopupIncrement++;
        }
    }
    // ---------------- Interactive "choose a player" flow ----------------

    // Master broadcasts that the current player must choose, and (since master does
    // not deserialize its own write) shows the menu locally if master is the chooser.
    public void StartChoosePrompt(int mode)
    {
        gameVariables.ChooseMode = mode;
        gameVariables.ChoosingPlayerIndex = gameVariables.CurrentPlayerIndex;
        gameVariables.ChoosePromptIncrement++;

        // Show the chooser on the space they just landed for everyone, before they pick.
        gameVariables.BoardVisualRefresh++;

        // Announce the landing (the post-choice "X chose Y" popup is separate, in ResolveChooseDrink).
        string chooserName = playerLists.playerNamesInGameDataList[gameVariables.CurrentPlayerIndex].String;
        gameVariables.PopupMessage = mode == 1
            ? chooserName + " landed on Choose Player to Swap!"
            : chooserName + " landed on Choose Someone to Drink!";
        gameVariables.PopupTargetPlayerIndex = -1;
        gameVariables.PopupExcludePlayerIndex = gameVariables.CurrentPlayerIndex; // chooser has the menu, skip the redundant popup
        gameVariables.PopupIncrement++;

        gameVariables.RequestSerialization();
        gameVariables.RefreshBoardVisualsOnly(); // master doesn't deserialize its own write
        if (playerChoiceMenu != null) playerChoiceMenu.ShowForLocalChooser();
    }

    // Master applies the choice, broadcasts who was chosen, then advances the turn.
    public void ResolveChooseDrink(int targetIndex)
    {
        int chooserIndex = gameVariables.CurrentPlayerIndex;
        if (targetIndex < 0 || targetIndex >= playerLists.playerNamesInGameDataList.Count
            || targetIndex == chooserIndex
            || Convert.ToInt32(playerLists.playerStatusInGameDataList[targetIndex].ToString()) > 0)
        {
            targetIndex = PickRandomOtherPlayer(chooserIndex);
        }

        string chooserName = playerLists.playerNamesInGameDataList[chooserIndex].String;
        string targetName = playerLists.playerNamesInGameDataList[targetIndex].String;
        string msg = chooserName + " chose " + targetName + " to drink!";

        gameVariables.LogEvent(msg);
        gameVariables.PopupMessage = msg;
        gameVariables.PopupTargetPlayerIndex = -1; // everyone sees who was chosen
        gameVariables.PopupExcludePlayerIndex = -1;
        gameVariables.PopupIncrement++;

        gameVariables.ChosenDrinkPlayerIndex = targetIndex; // target hears the drink cue
        gameVariables.ToggleChosenDrink++;

        gameVariables.ChoosingPlayerIndex = -1; // force any open menus to hide
        gameVariables.ChoosePromptIncrement++;
        // Remote choosers hide via CheckPrompt on deserialize, but master never deserializes its
        // own write -- so hide master's local menu directly (symmetric to StartChoosePrompt's
        // ShowForLocalChooser). Without this the menu lingers when master is the chooser and the
        // pick times out. Idempotent when master isn't the chooser (menu already hidden).
        if (playerChoiceMenu != null) playerChoiceMenu.HideMenu();

        NextPlayer(); // advances, reassigns relay ownership, and serializes everything above
    }

    // Master applies a swap choice (mode 1): trade spaces with the picked player, notify
    // everyone, fire the direction-appropriate swap cues, then advance. The chooser does NOT
    // re-trigger the effect of the space they arrive on (deliberate MVP: swap, then move on).
    public void ResolveChooseSwap(int targetIndex)
    {
        int chooserIndex = gameVariables.CurrentPlayerIndex;
        if (targetIndex < 0 || targetIndex >= playerLists.playerNamesInGameDataList.Count
            || targetIndex == chooserIndex
            || Convert.ToInt32(playerLists.playerStatusInGameDataList[targetIndex].ToString()) > 0)
        {
            targetIndex = PickRandomOtherPlayer(chooserIndex);
        }

        // Solo game (or no eligible target): nothing to swap with, just close out the turn.
        if (targetIndex != chooserIndex)
        {
            int chooserSpace = Convert.ToInt32(gameVariables.playerSpaceDataList[chooserIndex].ToString());
            int targetSpace = Convert.ToInt32(gameVariables.playerSpaceDataList[targetIndex].ToString());
            gameVariables.playerSpaceDataList[chooserIndex] = targetSpace;
            gameVariables.playerSpaceDataList[targetIndex] = chooserSpace;

            string chooserName = playerLists.playerNamesInGameDataList[chooserIndex].String;
            string targetName = playerLists.playerNamesInGameDataList[targetIndex].String;
            string msg = chooserName + " swapped places with " + targetName + "!";

            gameVariables.LogEvent(chooserName + " chose " + targetName + " to swap: " + chooserSpace + " <-> " + targetSpace);
            gameVariables.PopupMessage = msg;
            gameVariables.PopupTargetPlayerIndex = -1; // everyone sees who was chosen
            gameVariables.PopupExcludePlayerIndex = -1;
            gameVariables.PopupIncrement++;

            // Audio: the swapped target gets a personal "you got swapped" cue, everyone else
            // gets the global swap-happened cue. Both bump in this one write; ToggleGameAudio's
            // exclusive chain picks the right one per client (target branch is checked first).
            gameVariables.ChosenSwapPlayerIndex = targetIndex;
            gameVariables.ToggleChosenSwap++;
            gameVariables.ToggleSwapHappened++;
        }

        gameVariables.ChoosingPlayerIndex = -1; // force any open menus to hide
        gameVariables.ChoosePromptIncrement++;
        // Same master-doesn't-deserialize-its-own-write reasoning as ResolveChooseDrink.
        if (playerChoiceMenu != null) playerChoiceMenu.HideMenu();

        NextPlayer(); // advances, reassigns relay ownership, and serializes everything above
    }

    int PickRandomOtherPlayer(int excludeIndex)
    {
        int count = playerLists.playerNamesInGameDataList.Count;
        if (count <= 1) return excludeIndex;
        int idx = excludeIndex;
        int guard = 0;
        while ((idx == excludeIndex
                || Convert.ToInt32(playerLists.playerStatusInGameDataList[idx].ToString()) > 0)
               && guard < 100)
        {
            idx = UnityEngine.Random.Range(0, count);
            guard++;
        }
        return idx;
    }

    // Hand the relay's write-pen to whoever's turn it now is, so their menu pick can
    // serialize straight to master without a SetOwner round-trip at click time.
    public void AssignChoiceRelayOwner()
    {
        if (!Networking.LocalPlayer.isMaster || playerChoiceRelay == null) return;
        if (gameVariables.CurrentPlayerIndex < 0
            || gameVariables.CurrentPlayerIndex >= playerLists.playersInGameDataList.Count) return;
        int playerId = Convert.ToInt32(playerLists.playersInGameDataList[gameVariables.CurrentPlayerIndex].ToString());
        if (playerId < 0) return;
        VRCPlayerApi player = VRCPlayerApi.GetPlayerById(playerId);
        if (player != null && !Networking.IsOwner(player, playerChoiceRelay.gameObject))
        {
            Networking.SetOwner(player, playerChoiceRelay.gameObject);
        }
    }

    public bool ProcessRollAgain(SpaceSettings spaceSetting)
    {
        if (spaceSetting.RollAgain)
        {
            //Debug.Log("------------------------RollAgain------------------------");
            return true;
        }
        else
        {
            return false;
        }
    }
    public bool IsEnd(int space)
    {
        return boardGameSpaceSettings.transform.childCount - 1 == space;
    }
    public int CalculateLandingSpace(int roll, int space)
    {
        int totalSpaces = boardGameSpaceSettings.transform.childCount - 1;
        if (space + roll > totalSpaces)
        {
            //Debug.Log("Over Max");
            //Debug.Log("Total Spaces: " + totalSpaces.ToString());
            //Debug.Log("Current Space: " + space.ToString());
            //Debug.Log("Roll: " + roll.ToString());
            return totalSpaces - (roll - (totalSpaces - space));
        }
        else if(space + roll < 0)
        {
            //Debug.Log("Under Min? Are you dumb?");
            return 0;
        }
        else
        {
            return roll + space;
        }
    }
    private int FindFirstPlacePlayerIndex(int currentPlayerIndex)
    {
        int maxIndex = currentPlayerIndex;
        int maxSpace = Convert.ToInt32(gameVariables.playerSpaceDataList[maxIndex].ToString());
        for(int i = 0; i < gameVariables.playerSpaceDataList.Count; i++)
        {
            int spaceAtI = Convert.ToInt32(gameVariables.playerSpaceDataList[i].ToString());
            if(maxSpace < spaceAtI)
            {
                maxIndex = i;
                maxSpace = spaceAtI;
            }
        }
        return maxIndex;
    }
    private int FindLastPlacePlayerIndex(int currentPlayerIndex)
    {
        int minIndex = currentPlayerIndex;
        int minSpace = Convert.ToInt32(gameVariables.playerSpaceDataList[minIndex].ToString());
        for (int i = 0; i < gameVariables.playerSpaceDataList.Count; i++)
        {
            int spaceAtI = Convert.ToInt32(gameVariables.playerSpaceDataList[i].ToString());
            if (spaceAtI < minSpace)
            {
                minIndex = i;
                minSpace = spaceAtI;
            }
        }
        return minIndex;
    }
    public void ProcessMissedTurn(SpaceSettings spaceSetting)
    {
        if (spaceSetting.MissTurn)
        {
            //Debug.Log("Found Miss Turn, Updating List");
            gameVariables.missedTurnDataList[gameVariables.CurrentPlayerIndex] = true;
        }
    }
    public int ProcessSwapPlayer(SwapWithPlayer swapWithPlayer, int currentPlayerIndex)
    {
        
        if(swapWithPlayer == SwapWithPlayer.SwapWithFirst)
        {
            return FindFirstPlacePlayerIndex(currentPlayerIndex);
        }
        else if(swapWithPlayer == SwapWithPlayer.SwapWithLast)
        {
            return FindLastPlacePlayerIndex(currentPlayerIndex);
        }
        else
        {
            //Debug.Log("------------------------Can't swap with self------------------------");
            return currentPlayerIndex;
        }
    }
    public SwapWithPlayer ProcessSwapWithPlayer(SpaceSettings spaceSetting)
    {
        if (spaceSetting.SwapWithFirst)
        {
            //Debug.Log("------------------------SwapWithFirst------------------------");
            return SwapWithPlayer.SwapWithFirst;
        }
        if (spaceSetting.SwapWithLast)
        {
            //Debug.Log("------------------------SwapWithLast------------------------");
            return SwapWithPlayer.SwapWithLast;
        }
        return SwapWithPlayer.DontSwap;
    }
    public bool ProcessSendBackToStart(SpaceSettings spaceSetting)
    {
        if (spaceSetting.SendBackToStart)
        {
            //Debug.Log("------------------------SendBackToStart------------------------");
            return true;
        }
        else
        {
            return false;
        }
    }
    public int ProcessLeaderMoveBack(SpaceSettings spaceSetting)
    {
        if (spaceSetting.LeaderMoveBackXSpaces > 0)
        {
            int leaderIndex = FindFirstPlacePlayerIndex(gameVariables.CurrentPlayerIndex);
            int leaderSpace = Convert.ToInt32(gameVariables.playerSpaceDataList[leaderIndex].ToString());
            int newLeaderSpace = leaderSpace - spaceSetting.LeaderMoveBackXSpaces;
            if (newLeaderSpace < 0) newLeaderSpace = 0;
            if (newLeaderSpace == leaderSpace) return -1;
            gameVariables.playerSpaceDataList[leaderIndex] = newLeaderSpace;
            if (spaceSetting.LeaderDrinkXTimes > 0)
            {
                gameVariables.LeaderDrinkPlayerIndex = leaderIndex;
                gameVariables.ToggleLeaderDrink++;
            }
            string actorName = playerLists.playerNamesInGameDataList[gameVariables.CurrentPlayerIndex].String;
            string leaderName = playerLists.playerNamesInGameDataList[leaderIndex].String;
            string logEntry = actorName + " bumped " + leaderName + " (1st) back " + spaceSetting.LeaderMoveBackXSpaces + ": " + leaderSpace + " -> " + newLeaderSpace;
            if (spaceSetting.LeaderDrinkXTimes > 0) logEntry = logEntry + " + drinks " + spaceSetting.LeaderDrinkXTimes;
            gameVariables.LogEvent(logEntry);
            return leaderIndex;
        }
        return -1;
    }
    public void ProcessLandingLog(SpaceSettings spaceSetting, int finalLandingSpace)
    {
        string playerName = playerLists.playerNamesInGameDataList[gameVariables.CurrentPlayerIndex].String;
        string entry = "";

        if (spaceSetting.EveryoneDrinkXTimes > 0) entry = "Everyone drinks " + spaceSetting.EveryoneDrinkXTimes;
        else if (spaceSetting.GirlsDrink) entry = "Girl avatars drink";
        else if (spaceSetting.GuysDrink) entry = "Guy avatars drink";
        else if (spaceSetting.PatriotsDrink) entry = "Patriots drink";
        else if (spaceSetting.CommiesDrink) entry = "Commies drink";
        else if (spaceSetting.DrinkXTimes > 0) entry = playerName + " (" + finalLandingSpace + ") drinks " + spaceSetting.DrinkXTimes;
        else if (spaceSetting.DrinkWithHost) entry = playerName + " (" + finalLandingSpace + ") drinks with the host";
        else if (spaceSetting.ChooseSomeoneToDrink) entry = playerName + " (" + finalLandingSpace + ") chooses someone to drink";
        else if (spaceSetting.DrinkWhatYouRoll) entry = playerName + " (" + finalLandingSpace + ") drinks what they rolled";
        else if (spaceSetting.ImmuneFromDrinking) entry = playerName + " (" + finalLandingSpace + ") is immune from drinking";
        else if (spaceSetting.MissTurn) entry = playerName + " (" + finalLandingSpace + ") misses next turn";
        else if (spaceSetting.RollAgain) entry = playerName + " (" + finalLandingSpace + ") rolls again";

        if (entry.Length > 0) gameVariables.LogEvent(entry);
    }
    public int ProcessLandedSpaceMovement(SpaceSettings spaceSetting)
    {
        if (spaceSetting.MoveForwardXSpaces > 0)
        {
            //Debug.Log("------------------------MoveForwardXSpaces------------------------");
            //Debug.Log(spaceSetting.MoveForwardXSpaces.ToString() + " Spaces");
            return spaceSetting.MoveForwardXSpaces;
        }
        if (spaceSetting.MoveBackXSpaces > 0)
        {
            //Debug.Log("------------------------MoveBackXSpaces------------------------");
            //Debug.Log(spaceSetting.MoveBackXSpaces.ToString() + " Spaces");
            return spaceSetting.MoveBackXSpaces * -1;
        }
        return 0;
        
        //if (spaceSetting.DrinkWhatYouRoll)
        //{
        //    //Debug.Log("DrinkWhatYouRoll");
        //}
        //spaceSetting.ImmuneFromDrinking)
        //{
        //    //Debug.Log("ImmuneFromDrinking");
        //}
        //if (spaceSetting.MissTurn)
        //{
        //    //Debug.Log("MissTurn");
        //}
        //if (spaceSetting.DrinkWithHost)
        //{
        //    //Debug.Log("DrinkWithHost");
        //}
        //if (spaceSetting.ChooseSomeoneToDrink)
        //{
        //    //Debug.Log("ChooseSomeoneToDrink");
        //}
        //if (spaceSetting.GirlsDrink)
        //{
        //    //Debug.Log("GirlsDrink");
        //}
        //if (spaceSetting.GuysDrink)
        //{
        //    //Debug.Log("GuysDrink");
        //}
        //if (spaceSetting.Finish)
        //{
        //    //Debug.Log("Finish");
        //}
        //if (spaceSetting.Start)
        //{
        //    //Debug.Log("Start");
        //}
        //if (spaceSetting.DrinkXTimes > 0)
        //{
        //    //Debug.Log("DrinkXTimes");
        //}
        //if (spaceSetting.EveryoneDrinkXTimes > 0)
        //{
        //    //Debug.Log("EveryoneDrinkXTimes");
        //}
        
        //return space;
    }
    bool IsSameShuffledList(DataList tempList)
    {
        for(int i = 0;i < tempList.Count; i++)
        {
            if(tempList[i] != playerLists.playersInGameDataList[i])
            {
                return false;
            }
        }
        return true;
    }
    public void DisableDiceObjectInteract()
    {
        diceObjectInteract.SetActive(false);
        // Not this client's turn to roll (or the game ended/intro started) -- kill the
        // roll countdown and its pressure audio along with the dice.
        if (rollTimerBar != null) rollTimerBar.StopRollTimer();
    }
    public void TurnOnMusicPlayer()
    {
        musicPlayerObject.SetActive(true);
    }
    public void TurnOffMusicPlayer()
    {
        musicPlayerObject.SetActive(false);
    }
    public void TurnOffMusicPlayerVolume()
    {
        previousVolumeValue = volumeSlider.value;
        volumeSlider.value = 0;
    }
    public void TurnOnMusicPlayerVolume()
    {
        volumeSlider.value = previousVolumeValue;
    }
    public void ToggleLastAudio()
    {
        toggleGameAudio.ToggleSwapLastAudio();
    }
    public void ToggleFirstAudio()
    {
        toggleGameAudio.ToggleSwapFirstAudio();
    }
}
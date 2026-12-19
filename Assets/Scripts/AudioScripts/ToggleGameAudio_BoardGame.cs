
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

    public void ToggleAudio()
    {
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
                ToggleGameObject(SwapWithFirst);
            }
            else if(gameVariables.tmpSwapWithLastIncrement != gameVariables.SwapWithLastIncrement)
            {
                ToggleGameObject(SwapWithLast);
            }
            // Choose-swap resolve: both toggles bump in the same write, and this chain is
            // exclusive per client -- so the swapped target's personal cue is checked FIRST
            // (they hear only that), and everyone else falls through to the global cue.
            else if (gameVariables.tmpToggleChosenSwap != gameVariables.ToggleChosenSwap
                     && gameVariables.ChosenSwapPlayerIndex == playerLists.selfIndex)
            {
                ToggleGameObject(ChosenToSwap);
            }
            else if (gameVariables.tmpToggleSwapHappened != gameVariables.ToggleSwapHappened)
            {
                ToggleGameObject(SwapHappened);
            }
            else if (gameVariables.tmpToggleChooseSomeoneToDrink != gameVariables.ToggleChooseSomeoneToDrink)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(ChooseSomeoneToDrink);
                }
            }
            else if (gameVariables.tmpToggleDrink != gameVariables.ToggleDrink)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(Drink);
                }
            }
            else if (gameVariables.tmpToggleDrinkWithHost != gameVariables.ToggleDrinkWithHost)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(DrinkWithHost);
                }
            }
            else if (gameVariables.tmpToggleEveryoneDrink != gameVariables.ToggleEveryoneDrink)
            {
                ToggleGameObject(EveryoneDrink);
            }
            else if (gameVariables.tmpToggleGirlsDrink != gameVariables.ToggleGirlsDrink)
            {
                ToggleGameObject(GirlsDrink);
            }
            else if (gameVariables.tmpToggleGuysDrink != gameVariables.ToggleGuysDrink)
            {
                ToggleGameObject(GuysDrink);
            }
            else if (gameVariables.tmpTogglePatriotsDrink != gameVariables.TogglePatriotsDrink)
            {
                ToggleGameObject(PatriotsDrink);
            }
            else if (gameVariables.tmpToggleCommiesDrink != gameVariables.ToggleCommiesDrink)
            {
                ToggleGameObject(CommiesDrink);
            }
            else if (gameVariables.tmpToggleSendBackToStart != gameVariables.ToggleSendBackToStart)
            {
                ToggleGameObject(SendBackToStart);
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
                    ToggleGameObject(RollAgain);
                }
            }
            else if (gameVariables.tmpToggleImmune != gameVariables.ToggleImmune)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(Immune);
                }
            }
            else if (gameVariables.tmpToggleDrinkWhatYouRoll != gameVariables.ToggleDrinkWhatYouRoll)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(DrinkWhatYouRoll);
                }
            }
            else if (gameVariables.tmpToggleMissTurn != gameVariables.ToggleMissTurn)
            {
                if (gameVariables.PreviousPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(MissTurn);
                }
            }
            else if (gameVariables.tmpToggleLeaderDrink != gameVariables.ToggleLeaderDrink)
            {
                if (gameVariables.LeaderDrinkPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(LeaderDrink);
                }
            }
            else if (gameVariables.tmpToggleChosenDrink != gameVariables.ToggleChosenDrink)
            {
                if (gameVariables.ChosenDrinkPlayerIndex == playerLists.selfIndex)
                {
                    ToggleGameObject(ChosenToDrink);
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
    void ToggleGameObject(GameObject objectToToggle)
    {
        objectToToggle.SetActive(false);
        objectToToggle.SetActive(true);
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
        SwapWithLast.SetActive(false);
        SwapWithLast.SetActive(true);
    }
    public void ToggleSwapFirstAudio()
    {
        SwapWithLast.SetActive(false);
        SwapWithLast.SetActive(true);
    }
}

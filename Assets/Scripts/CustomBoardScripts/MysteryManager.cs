
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

public class MysteryManager : UdonSharpBehaviour
{
    [SerializeField] GameController_BoardGame gameController;
    [SerializeField] RollDiceHelper_BoardGame rollDiceHelper;
    [SerializeField] GameVariables_BoardGame gameVariables;
    [SerializeField] ImageSettings imageSettings;
    [SerializeField] TextSettings textSettings;
    [SerializeField] UpdateSpaces updateSpaces;

    [Header("Mystery Pool - Baked by Editor Script")]
    public string[] poolTypes;
    public int[] poolAmounts;
    public int[] poolSpaces;
    public int[] poolWeights;
    public int totalWeight;

    [Header("Board Visual Reference")]
    public GameObject boardSpacesVisual;

    [Header("Animation Settings")]
    public float spinDuration = 2.5f;
    public float minInterval = 0.04f;
    public float maxInterval = 0.3f;
    public AudioSource spinAudioSource;
    public AudioClip spinTickSound;
    public AudioClip spinLandSound;

    [Header("Runtime State")]
    [UdonSynced] public int mysteryResultIndex = -1;
    [UdonSynced] public int mysteryLandingSpace;
    [UdonSynced] public int mysteryResolveIncrement;
    int localMysteryResolveIncrement;

    bool isSpinning;
    float spinTimer;
    float nextTickTime;
    float tickInterval;
    int displayIndex;
    int targetIndex;
    GameObject activeSpaceObject;
    Text activeSpaceText;
    Renderer activeSpaceRenderer;

    SpaceSettings pendingSpaceSettings;
    bool waitingForSpinComplete;
    GameObject previousSpaceObject;
    Text previousSpaceText;
    Renderer previousSpaceRenderer;
    int previousSpaceIndex = -1;

    public bool IsSpinning()
    {
        return isSpinning;
    }

    public void ResetPreviousMysterySpace()
    {
        if (previousSpaceText != null)
        {
            previousSpaceText.text = textSettings.MysteryText;
        }
        if (previousSpaceRenderer != null && imageSettings.MysteryMat != null)
        {
            previousSpaceRenderer.material = imageSettings.MysteryMat;
        }
        // Keep the flag honest with the icon: once the space is back to "???", clear its baked
        // effect so a player *moved* onto it can't trigger a stale result. (Dice landings already
        // re-spin via CalculateRoll's IsMystery check; the movement loop reads flags directly.)
        if (previousSpaceIndex >= 0 && gameController != null)
        {
            ClearSpaceEffectFlags(gameController.GetSpace(previousSpaceIndex));
        }
    }

    public void ResolveMystery(int spaceIndex)
    {
        if (Networking.LocalPlayer.isMaster)
        {
            targetIndex = PickWeightedRandom();
            mysteryResultIndex = targetIndex;
            mysteryLandingSpace = pendingLandingSpace;
            mysteryResolveIncrement++;
            localMysteryResolveIncrement = mysteryResolveIncrement;
            Debug.Log($"[MysteryManager] Resolved mystery: index={targetIndex}, type={poolTypes[targetIndex]}, amount={poolAmounts[targetIndex]}, space={pendingLandingSpace}");
            RequestSerialization();
            StartSpinAnimation();
        }
    }

    public override void OnDeserialization()
    {
        if (mysteryResolveIncrement != localMysteryResolveIncrement)
        {
            localMysteryResolveIncrement = mysteryResolveIncrement;
            targetIndex = mysteryResultIndex;
            pendingLandingSpace = mysteryLandingSpace;
            StartSpinAnimation();
        }
    }

    void StartSpinAnimation()
    {
        Debug.Log($"[MysteryManager] StartSpinAnimation, targetIndex={targetIndex}, boardSpacesVisual={(boardSpacesVisual != null ? "assigned" : "NULL")}");

        if (updateSpaces != null) updateSpaces.ShowOutlineOnSpace(pendingLandingSpace);

        ResetPreviousMysterySpace();

        isSpinning = true;
        spinTimer = 0f;
        tickInterval = minInterval;
        nextTickTime = 0f;
        displayIndex = 0;

        activeSpaceObject = boardSpacesVisual.transform.GetChild(pendingLandingSpace).gameObject;

        Transform canvas = activeSpaceObject.transform.Find("Canvas");
        if (canvas != null)
        {
            Transform textObj = canvas.Find("Text (1)");
            if (textObj != null)
            {
                activeSpaceText = textObj.GetComponent<Text>();
            }
        }

        Transform spaceImage = activeSpaceObject.transform.Find("SpaceImage");
        if (spaceImage != null)
        {
            activeSpaceRenderer = spaceImage.GetComponent<Renderer>();
        }
    }

    void Update()
    {
        if (!isSpinning) return;

        spinTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(spinTimer / spinDuration);

        float easedProgress = progress * progress * progress;
        tickInterval = Mathf.Lerp(minInterval, maxInterval, easedProgress);

        if (spinTimer >= nextTickTime)
        {
            nextTickTime = spinTimer + tickInterval;

            if (progress < 0.85f)
            {
                displayIndex = Random.Range(0, poolTypes.Length);
            }
            else
            {
                displayIndex = targetIndex;
            }

            UpdateSpaceVisuals(displayIndex);

            if (spinTickSound != null && spinAudioSource != null && progress < 0.85f)
            {
                spinAudioSource.pitch = Mathf.Lerp(1.2f, 0.8f, easedProgress);
                spinAudioSource.PlayOneShot(spinTickSound);
            }
        }

        if (progress >= 1f)
        {
            isSpinning = false;
            displayIndex = targetIndex;
            UpdateSpaceVisuals(targetIndex);

            previousSpaceObject = activeSpaceObject;
            previousSpaceText = activeSpaceText;
            previousSpaceRenderer = activeSpaceRenderer;
            previousSpaceIndex = pendingLandingSpace;

            if (spinLandSound != null && spinAudioSource != null)
            {
                spinAudioSource.pitch = 1f;
                spinAudioSource.PlayOneShot(spinLandSound);
            }

            if (Networking.LocalPlayer.isMaster && waitingForSpinComplete)
            {
                waitingForSpinComplete = false;
                ApplyMysteryResult();
                rollDiceHelper.OnMysteryResolved();
            }
        }
    }

    void UpdateSpaceVisuals(int poolIndex)
    {
        if (poolIndex < 0 || poolIndex >= poolTypes.Length) return;

        string type = poolTypes[poolIndex];
        int amount = poolAmounts[poolIndex];

        if (activeSpaceText != null)
        {
            activeSpaceText.text = GetTextForType(type, amount);
        }
        if (activeSpaceRenderer != null)
        {
            activeSpaceRenderer.material = GetMaterialForType(type);
        }
    }

    int pendingLandingSpace;

    public void StartMysteryAndWait(SpaceSettings spaceSettings, int landingSpace)
    {
        Debug.Log($"[MysteryManager] StartMysteryAndWait called. Pool size={poolTypes.Length}, totalWeight={totalWeight}, landingSpace={landingSpace}");
        if (poolTypes == null || poolTypes.Length == 0)
        {
            Debug.LogError("[MysteryManager] Pool is empty! Run BoardGame > Generate Board From JSON to bake the mystery pool.");
            return;
        }
        pendingSpaceSettings = spaceSettings;
        pendingLandingSpace = landingSpace;
        waitingForSpinComplete = true;
        ResolveMystery(0);
    }

    void ApplyMysteryResult()
    {
        if (pendingSpaceSettings == null) return;
        if (targetIndex < 0 || targetIndex >= poolTypes.Length) return;

        string type = poolTypes[targetIndex];
        int amount = poolAmounts[targetIndex];

        ClearSpaceEffectFlags(pendingSpaceSettings);

        int spaces = (poolSpaces != null && targetIndex < poolSpaces.Length) ? poolSpaces[targetIndex] : 0;

        if (type == "drink") pendingSpaceSettings.DrinkXTimes = amount;
        else if (type == "everyoneDrink") pendingSpaceSettings.EveryoneDrinkXTimes = amount;
        else if (type == "rollAgain") pendingSpaceSettings.RollAgain = true;
        else if (type == "moveForward") pendingSpaceSettings.MoveForwardXSpaces = amount;
        else if (type == "moveBack") pendingSpaceSettings.MoveBackXSpaces = amount;
        else if (type == "swapWithFirst") pendingSpaceSettings.SwapWithFirst = true;
        else if (type == "swapWithLast") pendingSpaceSettings.SwapWithLast = true;
        else if (type == "missTurn") pendingSpaceSettings.MissTurn = true;
        else if (type == "drinkWhatYouRoll") pendingSpaceSettings.DrinkWhatYouRoll = true;
        else if (type == "drinkWithHost") pendingSpaceSettings.DrinkWithHost = true;
        else if (type == "chooseSomeoneToDrink") pendingSpaceSettings.ChooseSomeoneToDrink = true;
        else if (type == "chooseSwap") pendingSpaceSettings.ChooseSwap = true;
        else if (type == "girlsDrink") pendingSpaceSettings.GirlsDrink = true;
        else if (type == "guysDrink") pendingSpaceSettings.GuysDrink = true;
        else if (type == "patriotsDrink") pendingSpaceSettings.PatriotsDrink = true;
        else if (type == "commiesDrink") pendingSpaceSettings.CommiesDrink = true;
        else if (type == "immuneFromDrinking") pendingSpaceSettings.ImmuneFromDrinking = true;
        else if (type == "sendBackToStart") pendingSpaceSettings.SendBackToStart = true;
        else if (type == "leaderMoveBack")
        {
            pendingSpaceSettings.LeaderMoveBackXSpaces = spaces > 0 ? spaces : (amount > 0 ? amount : 3);
            pendingSpaceSettings.LeaderDrinkXTimes = (spaces > 0 && amount > 0) ? amount : 0;
        }

        string mysteryDesc = GetTextForType(type, amount).Replace("\n", " ");
        if (gameVariables != null) gameVariables.LogEvent("Mystery on " + pendingLandingSpace + " -> " + mysteryDesc);

        pendingSpaceSettings = null;
    }

    // Single source of truth for "wipe this space's effects" -- keeps IsMystery intact. Used
    // both when a mystery is freshly resolved (before applying the new result) and when a
    // resolved mystery reverts to "???". A NEW SpaceSettings effect property must be added here.
    void ClearSpaceEffectFlags(SpaceSettings ss)
    {
        if (ss == null) return;
        ss.RollAgain = false;
        ss.DrinkXTimes = 0;
        ss.SendBackToStart = false;
        ss.EveryoneDrinkXTimes = 0;
        ss.MoveBackXSpaces = 0;
        ss.MoveForwardXSpaces = 0;
        ss.DrinkWhatYouRoll = false;
        ss.SwapWithLast = false;
        ss.SwapWithFirst = false;
        ss.ImmuneFromDrinking = false;
        ss.MissTurn = false;
        ss.DrinkWithHost = false;
        ss.ChooseSomeoneToDrink = false;
        ss.ChooseSwap = false;
        ss.GirlsDrink = false;
        ss.GuysDrink = false;
        ss.PatriotsDrink = false;
        ss.CommiesDrink = false;
        ss.LeaderMoveBackXSpaces = 0;
        ss.LeaderDrinkXTimes = 0;
    }

    public SpaceSettings GetResolvedSpaceSettings()
    {
        return pendingSpaceSettings;
    }

    int PickWeightedRandom()
    {
        int total = 0;
        for (int i = 0; i < poolWeights.Length; i++) total += poolWeights[i];
        int roll = Random.Range(0, total);
        int cumulative = 0;
        for (int i = 0; i < poolWeights.Length; i++)
        {
            cumulative += poolWeights[i];
            if (roll < cumulative) return i;
        }
        return poolWeights.Length - 1;
    }

    string GetTextForType(string type, int amount)
    {
        if (type == "drink") return textSettings.DrinkXTimesText.Replace("{x}", amount.ToString());
        if (type == "everyoneDrink") return textSettings.EveryoneDrinkXTimesText.Replace("{x}", amount.ToString());
        if (type == "rollAgain") return textSettings.RollAgainText;
        if (type == "moveForward") return "Move Forward " + amount.ToString();
        if (type == "moveBack") return "Go Back " + amount.ToString() + " Spaces";
        if (type == "swapWithFirst") return textSettings.SwapWithFirstText;
        if (type == "swapWithLast") return textSettings.SwapWithLastText;
        if (type == "missTurn") return textSettings.MissTurnText;
        if (type == "drinkWhatYouRoll") return textSettings.DrinkWhatYouRollText;
        if (type == "drinkWithHost") return textSettings.DrinkWithHostText;
        if (type == "chooseSomeoneToDrink") return textSettings.ChooseSomeoneToDrinkText;
        if (type == "chooseSwap") return textSettings.ChooseSwapText;
        if (type == "girlsDrink") return textSettings.GirlsDrinkText;
        if (type == "guysDrink") return textSettings.GuysDrinkText;
        if (type == "patriotsDrink") return textSettings.PatriotsDrinkText;
        if (type == "commiesDrink") return textSettings.CommiesDrinkText;
        if (type == "immuneFromDrinking") return textSettings.ImmuneFromDrinkingText;
        if (type == "sendBackToStart") return textSettings.SendBackToStartText;
        if (type == "leaderMoveBack") return textSettings.LeaderMoveBackXSpacesText.Replace("{x}", amount.ToString());
        // Note: mystery spin animation only shows base text; combined drink amount is reflected post-resolution.
        return "???";
    }

    Material GetMaterialForType(string type)
    {
        if (type == "drink") return imageSettings.DrinkXTimesMat;
        if (type == "everyoneDrink") return imageSettings.EveryoneDrinkXTimesMat;
        if (type == "rollAgain") return imageSettings.RollAgainMat;
        if (type == "moveForward") return imageSettings.MoveForwardXSpacesMat;
        if (type == "moveBack") return imageSettings.MoveBackXSpacesMat;
        if (type == "swapWithFirst") return imageSettings.SwapWithFirstMat;
        if (type == "swapWithLast") return imageSettings.SwapWithLastMat;
        if (type == "missTurn") return imageSettings.MissTurnMat;
        if (type == "drinkWhatYouRoll") return imageSettings.DrinkWhatYouRollMat;
        if (type == "drinkWithHost") return imageSettings.DrinkWithHostMat;
        if (type == "chooseSomeoneToDrink") return imageSettings.ChooseSomeoneToDrinkMat;
        if (type == "chooseSwap") return imageSettings.ChooseSwapMat;
        if (type == "girlsDrink") return imageSettings.GirlsDrinkMat;
        if (type == "guysDrink") return imageSettings.GuysDrinkMat;
        if (type == "patriotsDrink") return imageSettings.PatriotsDrinkMat;
        if (type == "commiesDrink") return imageSettings.CommiesDrinkMat;
        if (type == "immuneFromDrinking") return imageSettings.ImmuneFromDrinkingMat;
        if (type == "sendBackToStart") return imageSettings.SendBackToStartMat;
        if (type == "leaderMoveBack") return imageSettings.LeaderMoveBackXSpacesMat;
        return imageSettings.MysteryMat;
    }

}

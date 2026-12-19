
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

// Local-only countdown bar shown above the "Roll the Dice!" notification while it's the
// local player's turn to roll. Purely visual/psychological pressure -- nothing happens at
// timeout (master's turn logic is untouched); the bar just sits empty and the optional
// audio holds at max volume until they finally roll.
//
// Started by GameController.CheckToUpdateDiceClickerInteract (same place the persistent
// popup shows) and stopped by GameController.RollDice / DisableDiceObjectInteract, so it
// only ever runs on the current roller's client.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class RollTimerBar : UdonSharpBehaviour
{
    [Tooltip("Used by the timeout auto-roll to kill the dice interact in the same frame.")]
    public GameController_BoardGame gameController;
    [Tooltip("Used by the timeout auto-roll: fires the dice's real Interact() handler (click sfx + roll relay + idle-audio cutoff), exactly as if they clicked.")]
    public RollDiceInteract_BoardGame rollDiceInteract;
    [Tooltip("When the bar empties, roll for the player automatically (client-side, identical to them clicking the dice). Off = the bar just sits empty and the audio stays at max until they roll.")]
    public bool autoRollOnTimeout = true;

    [Tooltip("Container for the bar (background + fill). Shown while the timer runs, hidden otherwise.")]
    public GameObject timerRoot;
    [Tooltip("Filled Image that drains 1 -> 0 over Roll Timeout.")]
    public Image timerBar;
    [Tooltip("Seconds the bar takes to fully drain.")]
    public float rollTimeout = 30f;

    [Header("Optional timeout-pressure audio")]
    [Tooltip("Optional play-on-awake audio object (e.g. drowning music). Toggled off->on when the timer starts, off when they roll. Volume ramps up as timeout approaches. Leave empty for no audio.")]
    public GameObject timeoutAudioObject;
    [Tooltip("AudioSource volume when the timer starts.")]
    public float audioStartVolume = 0.05f;
    [Tooltip("AudioSource volume at (and past) timeout.")]
    public float audioMaxVolume = 1f;

    bool running = false;
    float elapsed = 0f;
    AudioSource timeoutAudioSource;

    void Start()
    {
        if (timerRoot != null) timerRoot.SetActive(false);
        if (timeoutAudioObject != null)
        {
            timeoutAudioSource = timeoutAudioObject.GetComponent<AudioSource>();
            timeoutAudioObject.SetActive(false);
        }
    }

    void Update()
    {
        if (!running) return;
        elapsed += Time.deltaTime;
        float t = rollTimeout > 0f ? elapsed / rollTimeout : 1f;
        if (t > 1f) t = 1f;
        if (timerBar != null) timerBar.fillAmount = 1f - t;
        if (timeoutAudioSource != null)
        {
            timeoutAudioSource.volume = audioStartVolume + (audioMaxVolume - audioStartVolume) * t;
        }

        // Timeout: fire the dice's actual Interact() handler, client-side -- identical to a
        // physical click (click sfx, RollDice relay, idle notify-audio cutoff, and it disables
        // its own interact object). Interact dies in the same frame, so a simultaneous click
        // has nothing to land on -- no double roll. DisableDiceObjectInteract runs first so
        // this timer + drowning audio stop even if RollDice's validation bails.
        if (t >= 1f && autoRollOnTimeout && rollDiceInteract != null)
        {
            running = false;
            if (gameController != null) gameController.DisableDiceObjectInteract();
            rollDiceInteract.Interact();
        }
    }

    // Guarded so a double-fire in the same turn (e.g. intro end + dice timer both calling
    // CheckToUpdateDiceClickerInteract) doesn't restart the bar/music mid-ramp.
    public void StartRollTimer()
    {
        if (running) return;
        running = true;
        elapsed = 0f;
        if (timerRoot != null) timerRoot.SetActive(true);
        if (timerBar != null) timerBar.fillAmount = 1f;
        if (timeoutAudioObject != null)
        {
            // Off->on retriggers play-on-awake, matching ToggleGameAudio's pattern.
            timeoutAudioObject.SetActive(false);
            timeoutAudioObject.SetActive(true);
            if (timeoutAudioSource != null) timeoutAudioSource.volume = audioStartVolume;
        }
    }

    public void StopRollTimer()
    {
        running = false;
        elapsed = 0f;
        if (timerRoot != null) timerRoot.SetActive(false);
        if (timeoutAudioObject != null) timeoutAudioObject.SetActive(false);
    }
}

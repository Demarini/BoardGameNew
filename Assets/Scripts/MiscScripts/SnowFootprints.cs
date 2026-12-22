
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the cost of the deep snow's footprints down. Nothing here is synced: every player
/// runs their own copy.
///
/// The foot camera has to draw every avatar a second time to see where feet are. This script
/// only lets it do that every few frames (footprints do not need to be fresher than that), and
/// lets a player switch it off altogether from a menu button. With it off the snow still looks
/// the same; that player just stops getting new footprints.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class SnowFootprints : UdonSharpBehaviour
{
    [Tooltip("The camera under the snow that looks up at the players' feet.")]
    public Camera footCamera;

    [Tooltip("The foot camera draws once every this many frames. 1 = every frame.")]
    [Range(1, 6)]
    public int renderEveryFrames = 3;

    [Tooltip("Longest the foot camera may go without drawing, in seconds. At low frame rates this overrides the frame count above, so a running player's trail does not break up into separate dents.")]
    public float maxSecondsBetweenRenders = 0.09f;

    [Header("Menu button (optional)")]
    public Text buttonLabel;
    public string onText = "Snow Footprints: On";
    public string offText = "Snow Footprints: Off";

    bool footprintsOn = true;
    int framesSinceRender = 0;
    float secondsSinceRender = 0f;
    int avatarLayers = 0;
    int clearFramesLeft = 0;

    private void Start()
    {
        avatarLayers = footCamera.cullingMask;
        _ShowState();
    }

    private void Update()
    {
        if (!footprintsOn)
        {
            // Just switched off: the camera draws an empty picture (see ToggleFootprints) for a
            // frame or two, then stops.
            if (clearFramesLeft > 0)
            {
                clearFramesLeft = clearFramesLeft - 1;
                if (clearFramesLeft == 0) footCamera.enabled = false;
            }
            return;
        }

        // A camera that is enabled draws this frame; one that is disabled keeps its last picture,
        // which the snow goes on using until the next one.
        framesSinceRender = framesSinceRender + 1;
        secondsSinceRender = secondsSinceRender + Time.deltaTime;

        // Draw when enough frames have passed, or when waiting one more frame (assumed to take
        // as long as this one) would go past the time limit.
        bool tooLong = secondsSinceRender + Time.deltaTime > maxSecondsBetweenRenders;
        if (framesSinceRender >= renderEveryFrames || tooLong)
        {
            framesSinceRender = 0;
            secondsSinceRender = 0f;
            footCamera.enabled = true;
        }
        else
        {
            footCamera.enabled = false;
        }
    }

    // Called by the menu button. Local only.
    public void ToggleFootprints()
    {
        footprintsOn = !footprintsOn;

        if (footprintsOn)
        {
            footCamera.cullingMask = avatarLayers;
            framesSinceRender = renderEveryFrames;
        }
        else
        {
            // The snow keeps pressing in whatever the camera's last picture shows, so that picture
            // has to be emptied before the camera stops. Otherwise the feet in it would stay
            // stamped into the snow for good.
            footCamera.cullingMask = 0;
            footCamera.enabled = true;
            clearFramesLeft = 2;
        }

        _ShowState();
    }

    public void _ShowState()
    {
        if (buttonLabel == null) return;
        if (footprintsOn) buttonLabel.text = onText;
        else buttonLabel.text = offText;
    }
}

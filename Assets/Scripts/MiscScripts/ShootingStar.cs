
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

/// <summary>
/// Fires a shooting star every so often. The master picks the moment (a random delay between
/// minDelay and maxDelay) and syncs it, so everyone gets a star at the same time. Each player
/// then draws it in their own sky, in the direction they are facing, so nobody misses it.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class ShootingStar : UdonSharpBehaviour
{
    [Header("Objects")]
    [Tooltip("The object that streaks across the sky. Starts disabled.")]
    public Transform star;
    public TrailRenderer trail;
    public ParticleSystem glow;
    public ParticleSystem sparks;

    [Header("Timing (seconds; the master picks a random delay in this range)")]
    public float minDelay = 60f;
    public float maxDelay = 240f;

    [Header("Flight")]
    [Tooltip("How far away the star is drawn, in metres.")]
    public float distance = 220f;
    [Tooltip("Seconds the star takes to cross its path.")]
    public float flightTime = 1.1f;
    [Tooltip("Seconds to keep the star object alive after the flight so the trail can fade.")]
    public float lingerTime = 1.5f;
    [Tooltip("Last part of the flight (0-1) over which the star thins and dims to nothing, so it burns out instead of stopping dead.")]
    [Range(0.05f, 1f)]
    public float burnOutPortion = 0.4f;

    [Header("Path, in degrees, relative to where the player is facing")]
    [Tooltip("How far left or right of straight ahead the middle of the path may be.")]
    public float maxSideAngle = 15f;
    [Tooltip("Height above the horizon where the star starts.")]
    public float minStartElevation = 22f;
    public float maxStartElevation = 32f;
    [Tooltip("How many degrees of sky the star crosses sideways.")]
    public float minSweep = 20f;
    public float maxSweep = 35f;
    [Tooltip("How many degrees the star drops towards the horizon while it flies.")]
    public float minDrop = 8f;
    public float maxDrop = 16f;

    // Master increments this to fire a star; every client launches its own when it changes.
    [UdonSynced, FieldChangeCallback(nameof(StarCount))]
    public int starCount = 0;
    public int StarCount
    {
        set
        {
            starCount = value;
            _Launch();
        }
        get => starCount;
    }

    // Set by the Blizzard script while the sky is covered: no star is drawn.
    [HideInInspector] public bool suppressed = false;

    float delayTimer = 0f;
    float nextDelay = 0f;

    bool flying = false;
    bool lingering = false;
    float flightProgress = 0f;
    float lingerTimer = 0f;
    Vector3 pathStart;
    Vector3 pathEnd;
    float fullTrailWidth = 1f;

    private void Start()
    {
        star.gameObject.SetActive(false);
        fullTrailWidth = trail.widthMultiplier;
        nextDelay = Random.Range(minDelay, maxDelay);
    }

    private void Update()
    {
        if (Networking.LocalPlayer != null && Networking.LocalPlayer.isMaster)
        {
            delayTimer = delayTimer + Time.deltaTime;
            if (delayTimer > nextDelay)
            {
                delayTimer = 0f;
                nextDelay = Random.Range(minDelay, maxDelay);
                StarCount++;
                RequestSerialization();
            }
        }

        if (flying)
        {
            flightProgress = flightProgress + Time.deltaTime / flightTime;
            if (flightProgress >= 1f)
            {
                flightProgress = 1f;
                flying = false;
                lingering = true;
                lingerTimer = 0f;
                trail.emitting = false;
                glow.Stop();
                sparks.Stop();
            }
            star.position = Vector3.Lerp(pathStart, pathEnd, flightProgress);

            // Burn out: shrink the trail and the head glow to nothing over the last part of the
            // flight. Without this the trail retracts into a bright, full-width stump at the end.
            float strength = Mathf.Clamp01((1f - flightProgress) / burnOutPortion);
            strength = strength * strength * (3f - 2f * strength);
            trail.widthMultiplier = fullTrailWidth * strength;
            glow.transform.localScale = Vector3.one * strength;
        }
        else if (lingering)
        {
            lingerTimer = lingerTimer + Time.deltaTime;
            if (lingerTimer > lingerTime)
            {
                lingering = false;
                star.gameObject.SetActive(false);
            }
        }
    }

    // Starts one star for the local player. The underscore keeps it from being called over the network.
    public void _Launch()
    {
        VRCPlayerApi localPlayer = Networking.LocalPlayer;
        if (localPlayer == null) return;
        if (suppressed) return;

        // Which way the player is facing, flattened to a compass heading.
        VRCPlayerApi.TrackingData head = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 facing = head.rotation * Vector3.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.0001f)
        {
            // Looking straight up or down: use the top of the head instead.
            facing = head.rotation * Vector3.up;
            facing.y = 0f;
        }
        float heading = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

        // A random streak across the sky in front of them, travelling left or right and downwards.
        float middle = heading + Random.Range(-maxSideAngle, maxSideAngle);
        float sweep = Random.Range(minSweep, maxSweep);
        if (Random.value < 0.5f) sweep = -sweep;
        float startElevation = Random.Range(minStartElevation, maxStartElevation);
        float endElevation = Mathf.Max(startElevation - Random.Range(minDrop, maxDrop), 5f);

        pathStart = head.position + Quaternion.Euler(-startElevation, middle - sweep * 0.5f, 0f) * Vector3.forward * distance;
        pathEnd = head.position + Quaternion.Euler(-endElevation, middle + sweep * 0.5f, 0f) * Vector3.forward * distance;

        // Move first, then switch on and clear the trail, so nothing is drawn from the old position.
        star.position = pathStart;
        star.gameObject.SetActive(true);
        trail.widthMultiplier = fullTrailWidth;
        glow.transform.localScale = Vector3.one;
        trail.Clear();
        trail.emitting = true;
        glow.Play();
        sparks.Play();

        flightProgress = 0f;
        flying = true;
        lingering = false;
    }
}

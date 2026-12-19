
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

/// <summary>
/// Periodic blizzards. The master decides when a storm starts and ends and syncs that, so
/// everyone is in the same weather. Each player's game then fades the storm in and out:
/// thicker fog, a cloudier sky, wind-driven snow, and footprints that fill in faster.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class Blizzard : UdonSharpBehaviour
{
    [Header("Timing (seconds; the master picks random values in these ranges)")]
    public float minCalm = 300f;
    public float maxCalm = 600f;
    public float minStorm = 45f;
    public float maxStorm = 75f;
    [Tooltip("How long the storm takes to build up and to die down.")]
    public float fadeSeconds = 12f;

    [Header("Snow")]
    [Tooltip("The wind-driven snow that only falls during a storm.")]
    public ParticleSystem stormSnow;
    [Tooltip("Material of the snow trail texture (SnowTrailUpdate). Leave empty if there is no deep snow.")]
    public Material snowTrailMaterial;
    [Tooltip("How many times faster footprints fill in at the height of a storm.")]
    public float stormRefillSpeed = 4f;

    [Header("Fog (the scene's fog must be switched on, with density 0)")]
    public float stormFogDensity = 0.022f;
    public Color stormFogColor = new Color(0.2f, 0.25f, 0.32f, 1f);

    [Header("Sky")]
    [Tooltip("Skybox material that blends from the calm sky to the storm sky. Used as the sky while this object exists.")]
    public Material blendSkybox;

    [Header("Other")]
    [Tooltip("Optional. No shooting stars are shown while the sky is covered.")]
    public ShootingStar shootingStar;
    [Tooltip("Optional looping wind sound; its volume follows the storm.")]
    public AudioSource windAudio;
    public float windVolume = 0.5f;

    // True while a storm is on. Set by the master; everyone fades towards it.
    [UdonSynced, FieldChangeCallback(nameof(Storming))]
    public bool storming = false;
    public bool Storming
    {
        set
        {
            storming = value;
            if (stormSnow != null)
            {
                if (value) stormSnow.Play();
                else stormSnow.Stop();
            }
        }
        get => storming;
    }

    float phaseTimer = 0f;
    float phaseLength = 0f;
    float intensity = 0f;      // 0 = calm, 1 = full storm; what is currently shown
    float shownIntensity = -1f;
    float calmFogDensity = 0f;
    Color calmFogColor;

    private void Start()
    {
        calmFogDensity = RenderSettings.fogDensity;
        calmFogColor = RenderSettings.fogColor;
        if (blendSkybox != null) RenderSettings.skybox = blendSkybox;
        if (stormSnow != null) stormSnow.Stop();
        phaseLength = Random.Range(minCalm, maxCalm);
        _Apply();
    }

    private void Update()
    {
        if (Networking.LocalPlayer != null && Networking.LocalPlayer.isMaster)
        {
            phaseTimer = phaseTimer + Time.deltaTime;
            if (phaseTimer > phaseLength)
            {
                phaseTimer = 0f;
                Storming = !Storming;
                phaseLength = Storming ? Random.Range(minStorm, maxStorm) : Random.Range(minCalm, maxCalm);
                RequestSerialization();
            }
        }

        float target = storming ? 1f : 0f;
        if (intensity != target)
        {
            intensity = Mathf.MoveTowards(intensity, target, Time.deltaTime / Mathf.Max(fadeSeconds, 0.01f));
        }
        if (intensity != shownIntensity) _Apply();
    }

    // Pushes the current storm strength into the fog, sky, snow and sound.
    public void _Apply()
    {
        shownIntensity = intensity;
        // Ease in and out so the change does not start or stop abruptly.
        float strength = intensity * intensity * (3f - 2f * intensity);

        RenderSettings.fogDensity = Mathf.Lerp(calmFogDensity, stormFogDensity, strength);
        RenderSettings.fogColor = Color.Lerp(calmFogColor, stormFogColor, strength);

        if (blendSkybox != null) blendSkybox.SetFloat("_Blend", strength);
        if (snowTrailMaterial != null) snowTrailMaterial.SetFloat("_RefillBoost", Mathf.Lerp(1f, stormRefillSpeed, strength));
        if (shootingStar != null) shootingStar.suppressed = strength > 0.3f;

        if (windAudio != null)
        {
            windAudio.volume = windVolume * strength;
            if (strength > 0f && !windAudio.isPlaying) windAudio.Play();
            if (strength <= 0f && windAudio.isPlaying) windAudio.Stop();
        }
    }

    // For testing: start or end a storm right now (master only).
    public void _ToggleStormNow()
    {
        if (Networking.LocalPlayer == null || !Networking.LocalPlayer.isMaster) return;
        phaseTimer = 0f;
        Storming = !Storming;
        phaseLength = Storming ? Random.Range(minStorm, maxStorm) : Random.Range(minCalm, maxCalm);
        RequestSerialization();
    }
}

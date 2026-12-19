
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

public class RunSanta : UdonSharpBehaviour
{

    public Animator santaAnimController;
    public float santaTimer = 0;


    // The setter drives the animator directly: it runs on the master when the value is
    // assigned, and on every other client when the synced value arrives.
    [UdonSynced, FieldChangeCallback(nameof(SantaAnim))]
    public int santaAnim = 0;
    public int SantaAnim
    {
        set
        {
            santaAnim = value;
            santaAnimController.SetInteger("SantaMov", value);
        }
        get => santaAnim;
    }

    private void Start()
    {
        if (Networking.LocalPlayer.isMaster)
        {
            SantaAnim++;
            RequestSerialization();
        }
    }
    private void Update()
    {
        if (Networking.LocalPlayer.isMaster)
        {
            if (santaTimer > 240)
            {
                if (SantaAnim == 6)
                {
                    SantaAnim = 1;
                }
                else
                {
                    SantaAnim++;
                }
                RequestSerialization();
                santaTimer = 0;
            }
            else
            {
                santaTimer = Time.deltaTime + santaTimer;
            }
        }
    }
}

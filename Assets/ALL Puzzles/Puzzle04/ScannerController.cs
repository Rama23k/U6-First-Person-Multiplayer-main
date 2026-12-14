using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class ScannerController : NetworkBehaviour
{
    [Header("Scanner")]
    [SerializeField]
    private float scanRadius = 20f;

    [SerializeField]
    private float pulseSpeed = 25f;

    [SerializeField]
    private float cooldown = 1.5f;

    [Header("Pulse Visual")]
    [Tooltip("Material using the Custom/ScanPulse shader")]
    [SerializeField]
    private Material pulseMaterial;

    [Header("Audio (optional)")]
    [SerializeField]
    private AudioClip scanClip;

    [SerializeField]
    [Range(0f, 1f)]
    private float scanVolume = 0.8f;

    private float nextScanTime;

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
            enabled = false;
            return;
        }
    }

    private void Update()
    {
        if (!IsOwner)
            return;

        if (Keyboard.current == null)
            return;

        if (!Keyboard.current.qKey.wasPressedThisFrame)
            return;

        if (Time.time < nextScanTime)
            return;

        PerformScan();
    }

    private void PerformScan()
    {
        PlayerRole role =
            GetComponent<PlayerRole>();

        if (role == null)
        {
            Debug.LogWarning(
                "ScannerController: PlayerRole not found."
            );
            return;
        }

        if (!role.IsRobot)
        {
            Debug.Log(
                "Only the Robot can use the scanner."
            );
            return;
        }

        nextScanTime = Time.time + cooldown;

        // 1) Pulse wave + sound (local)
        PlayPulseLocal(transform.position);

        // 2) Post processing (Robot screen only)
        if (ScanPostProcess.Instance != null)
            ScanPostProcess.Instance.Play();

        // 3) Let the other player see the wave too (visual only,
        //    objects are still revealed only for the Robot).
        ScanVisualRpc(transform.position);

        // 4) Reveal objects as the wave reaches them
        ScanRevealable[] objects =
            FindObjectsByType<ScanRevealable>(
                FindObjectsSortMode.None
            );

        int revealedCount = 0;

        foreach (ScanRevealable obj in objects)
        {
            if (obj == null)
                continue;

            float distance =
                Vector3.Distance(
                    transform.position,
                    obj.transform.position
                );

            if (distance <= scanRadius)
            {
                obj.RevealDelayed(distance / pulseSpeed);
                revealedCount++;
            }
        }

        Debug.Log(
            $"Scanner activated. Revealed objects: {revealedCount}"
        );
    }

    [Rpc(SendTo.NotMe)]
    private void ScanVisualRpc(Vector3 position)
    {
        PlayPulseLocal(position);
    }

    private void PlayPulseLocal(Vector3 position)
    {
        float duration = scanRadius / pulseSpeed;

        if (pulseMaterial != null)
        {
            ScanPulse.Spawn(
                pulseMaterial,
                position,
                scanRadius,
                duration
            );
        }

        if (scanClip != null)
        {
            AudioSource.PlayClipAtPoint(
                scanClip,
                position,
                scanVolume
            );
        }
    }
}
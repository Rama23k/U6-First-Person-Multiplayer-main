using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class FuseCabinet : NetworkBehaviour
{
    [Header("Cabinet Door")]
    [SerializeField] private Transform cabinetDoor;

    [SerializeField]
    private Vector3 openRotation = new Vector3(0f, 90f, 0f);

    [Header("Door Animation")]
    [SerializeField] private float openDuration = 1.2f;

    [SerializeField]
    private AnimationCurve openCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [SerializeField, Range(0f, 10f)] private float overshootAngle = 4f;
    [SerializeField] private float settleDuration = 0.25f;

    [Header("Key Insert Animation")]
    [Tooltip("نقطة القفل: حطها Empty Object عند فتحة المفتاح. المحور الأمامي (Z) = اتجاه دخول المفتاح")]
    [SerializeField] private Transform keySlot;

    [Tooltip("المسافة اللي بيبدأ منها المفتاح قبل ما يدخل القفل")]
    [SerializeField] private float keyApproachDistance = 0.15f;

    [SerializeField] private float keyMoveDuration = 0.5f;
    [SerializeField] private float keyInsertDuration = 0.25f;
    [SerializeField] private float keyTurnDuration = 0.4f;

    [Tooltip("زاوية لف المفتاح حول محوره الأمامي")]
    [SerializeField] private float keyTurnAngle = 90f;

    [Tooltip("كم ثانية يبقى المفتاح ظاهر بعد ما الباب يبدأ يفتح")]
    [SerializeField] private float keyDespawnDelay = 0.5f;

    [Header("Optional Juice")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip keyInsertSound;
    [SerializeField] private AudioClip keyTurnSound;
    [SerializeField] private AudioClip openSound;

    private NetworkVariable<bool> isOpen =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private Quaternion closedRotation;
    private Quaternion openedRotation;
    private Coroutine doorRoutine;

    // سيرفر فقط: يمنع تشغيل التسلسل مرتين
    private bool isUnlocking;

    private void Awake()
    {
        if (cabinetDoor != null)
        {
            closedRotation = cabinetDoor.localRotation;
            openedRotation =
                closedRotation * Quaternion.Euler(openRotation);
        }
    }

    public override void OnNetworkSpawn()
    {
        isOpen.OnValueChanged += OnCabinetStateChanged;
        SnapDoor(isOpen.Value);
    }

    public override void OnNetworkDespawn()
    {
        isOpen.OnValueChanged -= OnCabinetStateChanged;
    }

    private void OnCabinetStateChanged(bool oldValue, bool newValue)
    {
        if (cabinetDoor == null)
            return;

        if (doorRoutine != null)
            StopCoroutine(doorRoutine);

        doorRoutine = StartCoroutine(AnimateDoor(newValue));

        PlaySound(newValue ? openSound : null);
    }

    private IEnumerator AnimateDoor(bool open)
    {
        Quaternion start = cabinetDoor.localRotation;
        Quaternion target = open ? openedRotation : closedRotation;

        Quaternion overshootTarget = target;
        if (open && overshootAngle > 0f)
        {
            overshootTarget =
                openedRotation *
                Quaternion.Euler(openRotation.normalized * overshootAngle);
        }

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / openDuration;
            float eased = openCurve.Evaluate(Mathf.Clamp01(t));

            cabinetDoor.localRotation =
                Quaternion.SlerpUnclamped(start, overshootTarget, eased);

            yield return null;
        }

        cabinetDoor.localRotation = overshootTarget;

        if (overshootTarget != target)
        {
            t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / settleDuration;
                float eased = Mathf.SmoothStep(0f, 1f, t);

                cabinetDoor.localRotation =
                    Quaternion.Slerp(overshootTarget, target, eased);

                yield return null;
            }
        }

        cabinetDoor.localRotation = target;
        doorRoutine = null;
    }

    private void SnapDoor(bool open)
    {
        if (cabinetDoor == null)
            return;

        cabinetDoor.localRotation =
            open ? openedRotation : closedRotation;
    }

    public void Interact(PlayerInteraction player)
    {
        if (player == null)
            return;

        if (isOpen.Value)
        {
            Debug.Log("Fuse cabinet is already open.");
            return;
        }

        if (player.HeldItem == null)
        {
            Debug.Log("You need the key to open the cabinet.");
            return;
        }

        KeyItem key = player.HeldItem.GetComponent<KeyItem>();

        if (key == null)
        {
            Debug.Log("This item is not the cabinet key.");
            return;
        }

        NetworkObject keyObject =
            player.HeldItem.GetComponent<NetworkObject>();

        if (keyObject == null)
        {
            Debug.LogError("Key has no NetworkObject.");
            return;
        }

        if (!keyObject.IsSpawned)
        {
            Debug.LogError("Key is not spawned on the network.");
            return;
        }

        OpenCabinetRpc(
            player.OwnerClientId,
            new NetworkObjectReference(keyObject)
        );
    }

    [Rpc(SendTo.Server)]
    private void OpenCabinetRpc(
        ulong clientId,
        NetworkObjectReference keyReference)
    {
        if (isOpen.Value || isUnlocking)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId, out var client))
            return;

        if (client.PlayerObject == null)
            return;

        if (!keyReference.TryGet(out NetworkObject keyObject))
        {
            Debug.LogError("Could not find key NetworkObject.");
            return;
        }

        KeyItem key = keyObject.GetComponent<KeyItem>();
        PickupItem pickup = keyObject.GetComponent<PickupItem>();

        if (key == null || pickup == null)
        {
            Debug.LogError("Key needs KeyItem + PickupItem.");
            return;
        }

        if (pickup.HeldBy.Value != clientId)
        {
            Debug.Log("Player is not holding the key.");
            return;
        }

        StartCoroutine(UnlockSequence(keyObject, pickup));
    }

    // يشتغل على السيرفر فقط
    private IEnumerator UnlockSequence(
        NetworkObject keyObject,
        PickupItem pickup)
    {
        isUnlocking = true;

        if (keySlot != null)
        {
            Transform keyTransform = keyObject.transform;

            // فك المفتاح من حالة "الإمساك" عشان PickupItem.LateUpdate
            // يوقف يحرّكه كل فريم (وإلا بيغلب MoveKey ويخفي الأنيميشن).
            pickup.ReleaseForScriptedMove();

            if (keyTransform.parent != null)
                keyTransform.SetParent(null, true);

            // منع أي تصادم أو تفاعل أثناء الأنيميشن
            Collider[] colliders =
                keyObject.GetComponentsInChildren<Collider>();
            foreach (var c in colliders)
                c.enabled = false;

            Vector3 approachPos =
                keySlot.position - keySlot.forward * keyApproachDistance;
            Vector3 insertedPos = keySlot.position;
            Quaternion alignedRot = keySlot.rotation;

            // 1) المفتاح يروح لنقطة الاقتراب ويتوجّه للقفل
            yield return MoveKey(
                keyTransform, approachPos, alignedRot, keyMoveDuration);

            // 2) يدخل بالقفل
            PlaySoundClientRpc(0);
            yield return MoveKey(
                keyTransform, insertedPos, alignedRot, keyInsertDuration);

            // 3) يلف
            PlaySoundClientRpc(1);
            Quaternion turnedRot =
                alignedRot * Quaternion.Euler(0f, 0f, keyTurnAngle);
            yield return MoveKey(
                keyTransform, insertedPos, turnedRot, keyTurnDuration);

            // وقفة صغيرة بعد اللف (إحساس القفل)
            yield return new WaitForSeconds(0.15f);
        }

        // 4) افتح الباب
        isOpen.Value = true;
        Debug.Log("Fuse cabinet unlocked!");

        // 5) استهلك المفتاح بعد ما الباب يبدأ يفتح
        yield return new WaitForSeconds(keyDespawnDelay);
        if (keyObject != null && keyObject.IsSpawned)
            keyObject.Despawn(true);

        isUnlocking = false;
    }

    private IEnumerator MoveKey(
        Transform key,
        Vector3 targetPos,
        Quaternion targetRot,
        float duration)
    {
        Vector3 startPos = key.position;
        Quaternion startRot = key.rotation;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);

            key.position = Vector3.Lerp(startPos, targetPos, eased);
            key.rotation = Quaternion.Slerp(startRot, targetRot, eased);

            yield return null;
        }

        key.position = targetPos;
        key.rotation = targetRot;
    }

    [ClientRpc]
    private void PlaySoundClientRpc(int soundIndex)
    {
        PlaySound(soundIndex == 0 ? keyInsertSound : keyTurnSound);
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }
}
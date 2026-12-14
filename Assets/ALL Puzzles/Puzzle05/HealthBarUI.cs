using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    [Header("UI")]

    // صورة الشريط: لازم Image Type = Filled
    [SerializeField]
    private Image fillImage;

    // نص اختياري (مثلاً 100 / 100)
    [SerializeField]
    private TMP_Text healthText;

    [Header("Look")]

    // سرعة النعومة في نزول وطلوع الشريط (0 = فوري)
    [SerializeField]
    private float smoothSpeed = 4f;

    private PlayerHealth health;
    private float targetFill = 1f;


    private void Update()
    {
        // البحث عن اللاعب المحلي لحد ما ينعمل Spawn
        if (health == null)
        {
            TryFindLocalPlayer();
        }

        if (fillImage == null)
            return;

        if (smoothSpeed <= 0f)
        {
            fillImage.fillAmount = targetFill;
            return;
        }

        fillImage.fillAmount =
            Mathf.MoveTowards(
                fillImage.fillAmount,
                targetFill,
                smoothSpeed * Time.deltaTime
            );
    }


    private void TryFindLocalPlayer()
    {
        NetworkManager nm = NetworkManager.Singleton;

        if (nm == null || !nm.IsClient)
            return;

        NetworkObject playerObject =
            nm.LocalClient?.PlayerObject;

        if (playerObject == null)
            return;

        health =
            playerObject.GetComponent<PlayerHealth>();

        if (health == null)
            return;

        health.CurrentHealth.OnValueChanged +=
            OnHealthChanged;

        targetFill = GetNormalized(health.CurrentHealth.Value);

        if (fillImage != null)
            fillImage.fillAmount = targetFill;

        UpdateText(health.CurrentHealth.Value);
    }


    private void OnHealthChanged(int oldValue, int newValue)
    {
        targetFill = GetNormalized(newValue);
        UpdateText(newValue);
    }


    private float GetNormalized(float value)
    {
        if (health == null || health.MaxHealth <= 0f)
            return 0f;

        return Mathf.Clamp01(value / health.MaxHealth);
    }


    private void UpdateText(float value)
    {
        if (healthText == null || health == null)
            return;

        healthText.text =
            Mathf.CeilToInt(value) +
            " / " +
            Mathf.CeilToInt(health.MaxHealth);
    }


    private void OnDestroy()
    {
        if (health != null)
        {
            health.CurrentHealth.OnValueChanged -=
                OnHealthChanged;
        }
    }
}
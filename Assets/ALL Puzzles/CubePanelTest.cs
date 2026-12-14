
using UnityEngine;
using Unity.Netcode;

public class CubePanelTest : MonoBehaviour
{
    [Header("UI")]
    [SerializeField]
    private GameObject testPanel;

    private void Start()
    {
        if (testPanel != null)
        {
            testPanel.SetActive(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Check if the object is a player
        PlayerMovement player =
            other.GetComponentInParent<PlayerMovement>();

        if (player == null)
            return;

        // Multiplayer: only show UI for local player
        NetworkObject netObj =
            player.GetComponent<NetworkObject>();

        if (netObj != null && !netObj.IsOwner)
            return;

        Debug.Log("PLAYER ENTERED TEST CUBE!");

        ShowPanel();
    }

    public void ShowPanel()
    {
        if (testPanel == null)
        {
            Debug.LogError("Test Panel NOT assigned!");
            return;
        }

        testPanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Debug.Log("TEST PANEL OPENED!");
    }

    public void ClosePanel()
    {
        if (testPanel != null)
        {
            testPanel.SetActive(false);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Debug.Log("TEST PANEL CLOSED!");
    }
}

using TMPro;
using UnityEngine;

// One row in the lobby's Player Profiles panel. Spawned locally by LobbyManager, not networked.
public class LobbyPlayerProfile : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI displayNameText;
    [SerializeField] GameObject readyMarker;

    public void Setup(string displayName, bool isReady)
    {
        displayNameText.text = displayName;
        readyMarker.SetActive(isReady);
    }
}

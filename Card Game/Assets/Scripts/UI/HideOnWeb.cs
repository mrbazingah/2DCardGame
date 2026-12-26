using UnityEngine;

// For things that can't work in a browser, such as the quit buttons, since a page can't close its own tab
public class HideOnWeb : MonoBehaviour
{
    void Awake()
    {
        if (Application.platform == RuntimePlatform.WebGLPlayer) { gameObject.SetActive(false); }
    }
}

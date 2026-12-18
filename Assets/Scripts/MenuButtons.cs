using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuButtons : MonoBehaviour
{
    [Tooltip("Scene to load on Start. Leave empty to just hide the menu and stay in this scene.")]
    [SerializeField] string sceneToLoad = "";

    [Tooltip("The menu to hide on Start, usually the Canvas. Leave empty to hide this object.")]
    [SerializeField] GameObject menu;

    [Tooltip("Objects to switch on when Start is pressed, such as the cubes. Optional.")]
    [SerializeField] GameObject[] showOnStart;

    public void StartGame()
    {
        Debug.Log("[Menu] Start");

        if (!string.IsNullOrEmpty(sceneToLoad))
        {
            SceneManager.LoadScene(sceneToLoad);
            return;
        }

        foreach (var go in showOnStart)
            if (go != null) go.SetActive(true);

        (menu != null ? menu : gameObject).SetActive(false);
    }

    public void ExitGame()
    {
        Debug.Log("[Menu] Exit");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}

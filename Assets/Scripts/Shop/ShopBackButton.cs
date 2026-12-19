using UnityEngine;
using UnityEngine.UI;

/// <summary>Back button for the Shop scene: returns to the main menu through the normal scene transition.</summary>
public sealed class ShopBackButton : MonoBehaviour
{
    public string scene = "MainMenu";
    void Awake()
    {
        var b = GetComponent<Button>();
        if (b) b.onClick.AddListener(() =>
        {
            if (SceneTransitionManager.Instance) SceneTransitionManager.Instance.Transition(scene);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        });
    }
}

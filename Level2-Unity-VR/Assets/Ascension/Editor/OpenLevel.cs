using UnityEditor;
using UnityEditor.SceneManagement;

namespace Ascension.EditorTools
{
    public static class OpenLevel
    {
        [MenuItem("Ascension/Open Level 2 Scene")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Ascension/Scenes/L2_TestOfFaith.unity");
        }
    }
}

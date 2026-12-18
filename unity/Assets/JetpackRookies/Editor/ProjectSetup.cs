#if UNITY_EDITOR
using UnityEditor;

namespace JetpackRookies.EditorTools
{
    /// Project settings online play needs: keep the game running when its window isn't focused
    /// (a host must keep simulating while you look at another window, and test copies run side by side).
    [InitializeOnLoad]
    static class ProjectSetup
    {
        static ProjectSetup()
        {
            if (!PlayerSettings.runInBackground) PlayerSettings.runInBackground = true;
        }
    }
}
#endif

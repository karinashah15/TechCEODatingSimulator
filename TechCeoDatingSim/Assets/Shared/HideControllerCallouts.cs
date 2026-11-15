using Unity.VRTemplate;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechCeoDatingSim.Shared
{
    /// <summary>
    /// Switches off the VR Template's controller "callouts" (the little labels that float by the
    /// controllers saying what each button does: "Affordance Callouts Left/Right" in the XR rig
    /// prefab) in every scene, as soon as it loads. Delete this file to have them back.
    /// </summary>
    static class HideControllerCallouts
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var callout in Object.FindObjectsByType<Callout>(FindObjectsInactive.Include))
            {
                // the whole set of labels for that controller, if it's grouped, else just this one
                var target = callout.transform;
                for (var t = callout.transform; t != null; t = t.parent)
                    if (t.name.StartsWith("Affordance Callouts"))
                    {
                        target = t;
                        break;
                    }
                target.gameObject.SetActive(false);
            }
        }
    }
}

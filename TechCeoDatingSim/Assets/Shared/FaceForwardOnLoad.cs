using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechCeoDatingSim.Shared
{
    /// <summary>
    /// When the title screen loads, turns the player to face it. The headset keeps the way you are
    /// physically facing across scene loads, so after turning round to press MENU (it's behind you
    /// at the table) the title room would load with the menu behind you. A moment after the scene
    /// loads (once the headset's pose has reached the camera) the XR rig is turned about your head
    /// so you look the way the rig points in the scene: at the menu. Small differences (under 25
    /// degrees) are left alone. Add other scene names to k_Scenes to do the same there.
    /// </summary>
    static class FaceForwardOnLoad
    {
        static readonly HashSet<string> k_Scenes = new HashSet<string> { "TitleScene" };
        const float k_MinAngle = 25f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !k_Scenes.Contains(scene.name))
                return;
            var origin = Object.FindAnyObjectByType<XROrigin>();
            if (origin == null)
                return;
            var go = new GameObject("Face Forward On Load");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<Runner>().Begin(origin);
        }

        sealed class Runner : MonoBehaviour
        {
            public void Begin(XROrigin origin) => StartCoroutine(Turn(origin));

            IEnumerator Turn(XROrigin origin)
            {
                // the way the scene meant you to face, before anything moves the rig
                var forward = Vector3.ProjectOnPlane(origin.transform.forward, origin.transform.up);
                // a few frames for the headset's pose to reach the camera
                for (int i = 0; i < 3; i++)
                    yield return null;
                if (origin != null && origin.Camera != null && forward.sqrMagnitude > 1e-6f)
                {
                    var up = origin.transform.up;
                    var looking = Vector3.ProjectOnPlane(origin.Camera.transform.forward, up);
                    if (looking.sqrMagnitude > 1e-6f && Vector3.Angle(looking, forward) > k_MinAngle)
                        origin.MatchOriginUpCameraForward(up, forward.normalized);
                }
                Destroy(gameObject);
            }
        }
    }
}

using System.Collections;
using UnityEngine;

namespace HS2PostProcessing.Effects.Skin
{
    /// <summary>
    /// Finds Hooah's smartphone cameras ("camera_colorable") and puts the screen-space SSS on them too,
    /// as Graphics' HoohSmartphoneScanner did, so a character on a phone screen is scattered as in the
    /// picture. Scans the CommonSpace hierarchy every few seconds because the phone appears after the
    /// scene settles.
    /// </summary>
    internal sealed class SmartphoneSSSScanner : MonoBehaviour
    {
        private void OnEnable()
        {
            StartCoroutine(Scan());
        }

        private IEnumerator Scan()
        {
            while (true)
            {
                GameObject root = GameObject.Find("CommonSpace");
                if (root != null)
                    Scan(root.transform);
                yield return new WaitForSecondsRealtime(5f);
            }
        }

        private static void Scan(Transform t)
        {
            for (int i = 0; i < t.childCount; ++i)
            {
                Transform child = t.GetChild(i);
                if (child.gameObject.name == "camera_colorable")
                {
                    Camera cam = child.GetComponentInChildren<Camera>();
                    if (cam != null)
                        SSSMirrorHooks.Register(cam, false);
                }
                Scan(child);
            }
        }
    }
}

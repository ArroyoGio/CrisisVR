using UnityEngine;

// GLAB-S14: condiciones de prueba. En VR (Quest) la resolucion la controla el HMD,
// por eso solo se fuerza vSync off y se resuelve la resolucion si NO hay XR activo.
public class XboxTestSettings : MonoBehaviour
{
    void Awake()
    {
        QualitySettings.vSyncCount = 0;
        if (!UnityEngine.XR.XRSettings.isDeviceActive)
            Screen.SetResolution(1920, 1080, true);
    }
}

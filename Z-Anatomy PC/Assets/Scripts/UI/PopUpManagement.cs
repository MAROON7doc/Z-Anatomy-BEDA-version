using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PopUpManagement : MonoBehaviour
{
    public static PopUpManagement Instance;
    public GameObject canvas;
    public GameObject popUpPrefab;

    private void Awake()
    {
        Instance = this;
    }

    public void Show(string message)
    {
        Show(message, 3f);
    }

    public void Show(string message, float length)
    {
        if (ZAnatomy.UI.AdvancedToastManager.Instance != null)
        {
            var severity = ZAnatomy.UI.AdvancedToastManager.InferSeverity(message);
            ZAnatomy.UI.AdvancedToastManager.Instance.Show(message, severity, length);
            return;
        }

        PopUpMessage popUp = Instantiate(popUpPrefab, canvas.transform).GetComponent<PopUpMessage>();
        popUp.Show(message, length);
    }
}

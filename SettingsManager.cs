using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SettingsManager : MonoBehaviour
{
    /// <summary>
    /// Manages the game settings.
    /// </summary>

    // Variables pertaining to UI objects that can be updated in the Unity editor.
    [SerializeField] Slider volumeSlider, sensitivitySlider;
    [SerializeField] Toggle fullscreenToggle, tutorialToggle;

    // Start is called before the first frame update.
    void Start()
    {
        // Set the UI field values according to the pre-existing settings.
        volumeSlider.value = Master.volume;
        sensitivitySlider.value = Master.mouseSensitivity;
        fullscreenToggle.isOn = Screen.fullScreen;
        tutorialToggle.isOn = Master.tutorial;
    }

    // Update is called once per frame.
    void Update()
    {
        // Change the settings according to the UI field values.
        // Full screen mode is changed in the SetFullscreen method.
        Master.volume = volumeSlider.value;
        Master.mouseSensitivity = sensitivitySlider.value;
        Master.tutorial = tutorialToggle.isOn;
    }

    public void ResetDefaults()
    {
        /// <summary>
        /// Change the settings and UI field values back to the default values.
        /// </summary>

        volumeSlider.value = Master.defVolume;
        sensitivitySlider.value = Master.defSensitivity;
        fullscreenToggle.isOn = false;
        SetFullscreen();
        tutorialToggle.isOn = Master.defTutorial;
    }

    public void SetFullscreen()
    {
        /// <summary>
        /// Set full screen mode according to the full screen setting.
        /// </summary>

        Screen.fullScreen = fullscreenToggle.isOn;
    }
}
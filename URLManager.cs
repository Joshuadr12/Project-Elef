using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

public class URLManager : MonoBehaviour, IPointerClickHandler
{
    /// <summary>
    /// Manages the hyperlinks among the copyright and licensing menu.
    /// </summary>

    [SerializeField, TextArea(6, 9), Tooltip("The text is divided into sections for easier editing.")] List<string> sections;

    TMP_Text text;

    // Start is called before the first frame update.
    void Start()
    {
        // Combine the text sections into one text object.
        text = GetComponent<TMP_Text>();
        text.text = "";
        foreach (string section in sections)
            text.text += section;
    }

    public void OnPointerClick (PointerEventData eventData)
    {
        // Check if a hyperlink has been clicked and open the URL if so.
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            int index = TMP_TextUtilities.FindIntersectingLink(text, Input.mousePosition, null);
            if (index > -1)
                Application.OpenURL(text.textInfo.linkInfo[index].GetLinkID());
        }
    }
}
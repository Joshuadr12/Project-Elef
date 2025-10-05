using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class MessageManager : MonoBehaviour
{
    /// <summary>
    /// Manages the text messages that appear during gameplay.
    /// </summary>

    // Global variables.
    public static MessageManager manager = null;
    public static int activeMessage = -1;

    // Variables that can be updated in the Unity editor.
    [SerializeField, Tooltip("The lifespan of a message in seconds, not including the transition time.")] int messageTime = 10;
    [SerializeField] GameObject messageBox;

    // Miscellaneous variables.
    string message = null;
    TMP_Text textObject = null;

    // Start is called before the first frame update.
    void Start()
    {
        manager = this;
        textObject = messageBox.transform.GetChild(0).GetComponent<TMP_Text>();
    }

    public async Task Skip()
    {
        /// <summary>
        /// An asynchronous task that waits for the player to "skip" the message by right-clicking.
        /// </summary>
        
        while (!Input.GetMouseButtonDown(1) || ElefPlayer.paused)
            await Task.Yield();
        await Task.Yield();
    }

    public async Task NewMessage(string m, bool skipInstant = false)
    {
        /// <summary>
        /// Displays a new message with the given content. If skipInstant is set to true, the transition is automatically skipped.
        /// </summary>
        
        activeMessage++;
        int id = activeMessage;

        message = "";
        messageBox.SetActive(true);
        int index = 0;
        Task skip = Skip();

        // The "transition" of a message takes place when it appears; the text accumulates one character at a time in quick succession, as if being typed. This gives the player time to read and follow along.
        while (index < m.Length)
        {
            // The message is aborted when a new one arrives.
            if (activeMessage == id)
            {
                // The transition itself can be skipped by right-clicking.
                if (skip.IsCompleted)
                {
                    message = m;
                    index = m.Length;
                }
                else
                    message += m[index];
                textObject.text = message;
            }
            index++;

            if (!skipInstant) { await Master.Delay(1f / 60f); }
        }

        // With the transition over, the message waits before leaving to give the player time to read.
        await Task.WhenAny(Skip(), Master.Delay(messageTime));
        if (activeMessage == id)
        {
            message = null;
            messageBox.SetActive(false);
        }
    }
}
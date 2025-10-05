using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using System.Threading.Tasks;

[RequireComponent(typeof(FirstPersonController))]
public class ElefPlayer : ElefEntity
{
    /// <summary>
    /// The functionality of the player character.
    /// </summary>

    // Global variables.
    public static ElefPlayer player;
    public static bool ready = false, paused = false,
        justDisabledFountain = false, wasOn = false;

    // Variables that can be updated in the Unity editor.
    [Tooltip("The distance from which the player can interact with objects/characters")]
    public float reach = 1;

    [SerializeField] GameObject uiMenu, interactBox;
    [SerializeField] TMP_Text interactText, chatText;
    [SerializeField]
    GameObject chatMenu, preScriptedMenu,
        pauseMenu, failMenu;
    [SerializeField] List<string> preScriptedPrompts;

    // Miscellaneous variables.
    FirstPersonController controller;
    Ray ray;
    RaycastHit rayHit;
    ElefEntity interactObj;
    ElefNPC talkingTo = null;
    bool tooFar;
    Vector3 screenCenter;

    // Start is called before the first frame update.
    void Start()
    {
        isNPC = GetComponent<ElefNPC>();
        player = this;
        ready = false;
        paused = false;
        justDisabledFountain = false;
        wasOn = false;
        Time.timeScale = 1;
        controller = GetComponent<FirstPersonController>();
        Time.timeScale = 1;

        Instructions();
    }

    // Update is called once per frame.
    void Update()
    {
        GetComponent<AudioSource>().volume = Master.volume / 2;
        controller.mouseSensitivity = Master.mouseSensitivity;
        interactBox.SetActive(false);

        // Check if the player is close enough to the residential area to initiate NPC behavior.
        if (transform.position.x >= -60 && !ready)
        {
            if (Master.tutorial)
                MessageManager.manager.NewMessage("Left-click on a character to talk to them. (Wait until they're done talking!)");
            ready = true;
        }

        // Leave conversation when applicable.
        if (currentConverse != null)
        {
            // The player leaves under any of two conditions: either everyone else has left or the player is too far away.
            tooFar = (Vector3.Distance(transform.position, currentConverse.lastFloor.transform.position) > reach * 5);
            if ((currentConverse.members.Count <= 1) || tooFar)
                LeaveConversation();
        }

        // Check if the player is looking at something to interact with.
        screenCenter = new Vector3(Camera.main.pixelWidth / 2, Camera.main.pixelHeight / 2, 0);
        ray = Camera.main.ScreenPointToRay(screenCenter);
        if (Physics.Raycast(ray, out rayHit, reach))
        {
            interactObj = rayHit.collider.GetComponent<ElefEntity>();
            if ((interactObj != null) && (interactObj.interactable.action != Interact.Interaction.None) && (!paused))
            {
                interactBox.gameObject.SetActive(true);
                interactText.text = interactObj.interactable.lookText;
                // Check if the player is clicking the interactable.
                if (Input.GetMouseButtonDown(0))
                    TriggerInteractable(interactObj);
                // Check if the player is middle-clicking an NPC for pre-scripted dialogue.
                else if (Input.GetMouseButtonDown(2) && interactObj.interactable.action == Interact.Interaction.Character)
                {
                    talkingTo = interactObj.GetComponent<ElefNPC>();
                    // Check if the player is interrupting the NPC.
                    if (talkingTo.isTalking)
                    {
                        string interruptMessage = $"{talkingTo.description} is talking/thinking.";
                        MessageManager.manager.NewMessage(interruptMessage, true);
                    }
                    else
                        Pause(preScriptedMenu);
                }
            }
        }

        // Pausing
        if (Input.GetKeyDown(KeyCode.Escape) && !paused)
            Pause(pauseMenu);
        controller.enabled = !paused;

        // Cursor hiding and locking
        Cursor.visible = paused;
        if (paused)
            Cursor.lockState = CursorLockMode.None;
        else
            Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnCollisionEnter(Collision collision)
    {
        // Check if the player is touching a hazard, which triggers the "fail" menu.
        if (collision.gameObject.tag == "Respawn")
            Pause(failMenu);
    }

    public void TriggerInteractable(ElefEntity obj)
    {
        /// <summary>
        /// Interact with the given ElefEntity object. The behavior depends on what type of interactable it is. (NPC, Door, or Lever)
        /// </summary>

        switch (obj.interactable.action)
        {
            // NPC interaction
            case Interact.Interaction.Character:
                talkingTo = obj.GetComponent<ElefNPC>();
                // Check if the player is interrupting the NPC.
                if (talkingTo.isTalking)
                {
                    string interruptMessage = $"{talkingTo.description} is talking/thinking.";
                    MessageManager.manager.NewMessage(interruptMessage, true);
                }
                else
                    Pause(chatMenu);
                break;
            // Door interaction
            case Interact.Interaction.Door:
                Teleport(obj);
                GetComponent<AudioSource>().Play();
                break;
            // Lever interaction
            case Interact.Interaction.Lever:
                // The NPCs know when the player pulls the lever.
                // This conditional and later ones prevent the player from using the lever to spam context messages.
                if (!justDisabledFountain)
                    wasOn = obj.interactable.on;

                // Toggle the lever.
                obj.interactable.on = !obj.interactable.on;
                if (obj.interactable.on)
                {
                    obj.interactable.pivot.Rotate(-90, 0, 0);
                    if (justDisabledFountain && wasOn == obj.interactable.on)
                        foreach (ElefNPC npc in Master.npcs)
                            npc.events.RemoveAt(npc.events.Count - 1);
                    else
                        foreach (ElefNPC npc in Master.npcs)
                            npc.NewMessage("The user pulled the lever and turned the fountain back on.", updateFountainStatus: false);
                }
                else
                {
                    obj.interactable.pivot.Rotate(90, 0, 0);
                    if (justDisabledFountain && wasOn == obj.interactable.on)
                        foreach (ElefNPC npc in Master.npcs)
                            npc.events.RemoveAt(npc.events.Count - 1);
                    else
                        foreach (ElefNPC npc in Master.npcs)
                            npc.NewMessage("The user pulled the lever and turned off the fountain.", updateFountainStatus: false);
                }

                justDisabledFountain = true;
                GetComponent<AudioSource>().Play();
                break;
            default:
                break;
        }
    }

    public void SendMessage()
    {
        /// <summary>
        /// Send a user message to the NPC being interacted with, initiating or progressing conversation.
        /// </summary>

        JoinConversation(talkingTo);
        hasSpoken = true;
        currentConverse.lastFloor = this;
        currentConverse.floor = talkingTo;
        talkingTo.NewMessage(chatText.text, "user");
    }

    public void SendTopic(int topic)
    {
        /// <summary>
        /// Send a pre-scripted prompt to the NPC being interacted with to receive a pre-scripted response.
        /// </summary>

        JoinConversation(talkingTo);
        hasSpoken = true;
        currentConverse.lastFloor = this;
        currentConverse.floor = talkingTo;
        talkingTo.NewMessage(preScriptedPrompts[topic], "user");

        talkingTo.topic = topic;
        // Check if the chosen topic ends the conversation.
        if (topic == 7)
            talkingTo.stillTalking = false;
    }

    public void Pause(GameObject menu)
    {
        /// <summary>
        /// Pause the gameplay and open the given menu.
        /// </summary>

        uiMenu.SetActive(false);
        Time.timeScale = 0;
        paused = true;
        menu.SetActive(true);
    }

    public void Resume(GameObject menu)
    {
        /// <summary>
        /// Close the given menu and resume gameplay.
        /// </summary>

        menu.SetActive(false);
        Time.timeScale = 1;
        paused = false;
        talkingTo = null;
        uiMenu.SetActive(true);
    }

    public async void Instructions()
    {
        /// <summary>
        /// The initial instructions for the player when the gameplay begins.
        /// </summary>

        if (Master.tutorial)
            await MessageManager.manager.NewMessage("Move your mouse to look around.");
        if (!ready && Master.tutorial)
            await MessageManager.manager.NewMessage("Press and hold W, A, S, and D to move forward, left, backward, and right.");
    }
}
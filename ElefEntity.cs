using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

public class ElefEntity : MonoBehaviour
{
    /// <summary>
    /// The parent class for ElefPlayer and ElefNPC, and applied directly to interactable objects. Aids in interaction, conversation, and pathfinding.
    /// </summary>

    // Variables that can be updated in the Unity editor.
    public string description;
    public int zone;
    [Tooltip("The transform that an NPC looks at when they approach this entity, normally this transform")] public Transform lookPoint;
    public Interact interactable;

    // Miscellaneous variables.
    [HideInInspector] public ElefNPC isNPC;
    [HideInInspector] public Conversation currentConverse = null;
    [HideInInspector] public bool hasSpoken = false;

    // Update is called once per frame.
    void Update()
    {
        // Lever behavior
        if (interactable.action == Interact.Interaction.Lever)
        {
            // Enable/disable the relevant objects, namely the fountain, according to the lever's status.
            foreach (GameObject disable in interactable.disableObjects)
                disable.SetActive(interactable.on);

            // The lever displays the jumping instructions when the player approaches.
            if (Vector3.Distance(transform.position, ElefPlayer.player.transform.position) <= 50)
            {
                if (!interactable.instructionsRead)
                {
                    if (Master.tutorial)
                        MessageManager.manager.NewMessage("Press the SPACE bar to jump. Try from the bigger hill to the smaller one!");
                    interactable.instructionsRead = true;
                }
            }
        }
    }

    public void Teleport(ElefEntity door)
    {
        /// <summary>
        /// Enter/exit through the given door entity by teleporting.
        /// </summary>

        // NPC behavior
        if (GetComponent<NavMeshAgent>() != null)
        {
            float portX = door.interactable.goToPos.x + UnityEngine.Random.value;
            float portZ = door.interactable.goToPos.z + UnityEngine.Random.value;
            Vector3 port = new Vector3(portX, transform.position.y, portZ);
            GetComponent<NavMeshAgent>().Warp(port);
        }
        // Player behavior
        else
            transform.position = door.interactable.goToPos;
        // Zone change
        zone = door.interactable.goToZone;

        // Tell the npcs to recalculate their pathfinding route if it involves this entity.
        foreach (ElefNPC npc in Master.npcs)
            if (npc.destination != null)
                npc.OnEntityTeleport(this);
    }

    public ElefEntity NextStepToDest(ElefEntity dest)
    {
        /// <summary>
        /// Calculates the next "step," or waypoint, to take to navigate to the given entity.
        /// </summary>

        // If the destination is in the same zone, then no waypoints are required.
        if (zone == dest.zone)
            return dest;

        // Otherwise, check for doors that lead to the same zone.
        ElefEntity planB = null;
        foreach (ElefEntity door in Master.zoneLinks)
        {
            if (zone == door.zone)
            {
                if (door.interactable.goToZone == dest.zone)
                    return door;
                planB = door;
            }
        }

        // If there is no such door, return any door in the same zone. This only happens when the two endpoints are in different houses, in which case, start by leaving the house.
        return planB;
    }

    public void JoinConversation(ElefEntity recipient)
    {
        /// <summary>
        /// Join, start, or continue a conversation with the given entity.
        /// </summary>

        hasSpoken = false;
        if (currentConverse == null)
        {
            // Neither entity is in a conversation, so a new one begins.
            if (recipient.currentConverse == null)
            {
                currentConverse = new Conversation();
                recipient.currentConverse = currentConverse;
                currentConverse.members.Clear();
                currentConverse.members.Add(this);
                currentConverse.members.Add(recipient);
                currentConverse.floor = this;
                currentConverse.lastFloor = recipient;
                // Context messages
                if (isNPC)
                    isNPC.NewMessage(currentConverse.ConversationMessage(this, Conversation.MessageType.StartNew));
                if (recipient.isNPC)
                    recipient.isNPC.NewMessage(currentConverse.ConversationMessage(recipient, Conversation.MessageType.StartNew));
            }

            // The recipient is already in a conversation, so this entity joins.
            else
            {
                currentConverse = recipient.currentConverse;
                currentConverse.members.Add(this);
                // Context message
                if (isNPC)
                    isNPC.NewMessage(currentConverse.ConversationMessage(this, Conversation.MessageType.JoinExisting));
            }
        }

        else
        {
            // This entity is already in a conversation, so the recipient joins.
            if (recipient.currentConverse == null)
            {
                recipient.currentConverse = currentConverse;
                currentConverse.members.Add(recipient);
                // Context messages
                foreach (ElefEntity m in recipient.currentConverse.members)
                    if (m.isNPC && m != recipient)
                        m.isNPC.NewMessage(currentConverse.ConversationMessage(this, Conversation.MessageType.Join3rdPerson));
            }

            // Both this and the recipient are in different conversations, so they merge into one conversation.
            else if (currentConverse != recipient.currentConverse)
            {
                // For entities in this conversation.
                foreach (ElefEntity person in currentConverse.members)
                    foreach (ElefEntity m in recipient.currentConverse.members)
                        if (person.isNPC)
                            person.isNPC.NewMessage(recipient.currentConverse.ConversationMessage(m, Conversation.MessageType.Join3rdPerson));

                // For entities in the other conversation.
                foreach (ElefEntity person in recipient.currentConverse.members)
                {
                    person.LeaveConversation();
                    person.currentConverse = currentConverse;
                    currentConverse.members.Add(person);
                    if (person.isNPC)
                        person.isNPC.NewMessage(currentConverse.ConversationMessage(person, Conversation.MessageType.JoinExisting));
                }
            }
            
            // If none of the above is true, it means the two entities are already in the same conversation together, in which case, no action is required.
        }
    }

    public void LeaveConversation()
    {
        /// <summary>
        /// Leave the current conversation.
        /// </summary>

        // Context messages
        foreach (ElefEntity m in currentConverse.members)
            if (m.isNPC && m != this)
                m.isNPC.NewMessage(currentConverse.ConversationMessage(this, Conversation.MessageType.Leave3rdPerson));
        if (isNPC)
            isNPC.NewMessage(currentConverse.ConversationMessage(this, Conversation.MessageType.Leave));

        currentConverse.members.Remove(this);
        currentConverse = null;
        hasSpoken = false;
    }
}


[Serializable]
public class Interact
{
    /// <summary>
    /// Stores data related to interactables, including NPCs, doors, and levers.
    /// </summary>

    public enum Interaction
    {
        None,
        Door,
        Character,
        Lever
    }

    // Variables that can be updated in the Unity editor.
    [Header("General")]
    public Interaction action;
    [Tooltip("The text to display when the player looks at the object")] public string lookText;
    [Header("Door")]
    [FormerlySerializedAs("goTo")] public Vector3 goToPos;
    public int goToZone;
    [Header("Lever")]
    public List<GameObject> disableObjects;
    public Transform pivot;

    // Miscellaneous variables for levers.
    [HideInInspector] public bool instructionsRead = false,
        on = true;
}


public class Conversation
{
    /// <summary>
    /// Manages conversation between entities.
    /// </summary>

    // A "dropdown" variable type used for formatting context messages.
    public enum MessageType
    {
        StartNew,
        JoinExisting,
        BringTo,
        Leave,
        Join3rdPerson,
        Leave3rdPerson
    }

    // Variables that can be updated in the Unity editor.
    public ElefEntity host = null, floor = null, lastFloor = null;
    public List<ElefEntity> members = new List<ElefEntity>();

    public string ConversationMessage(ElefEntity entity, MessageType messageType)
    {
        /// <summary>
        /// Formats and returns a message of the given type concerning the given entity.
        /// </summary>

        // Message types that are easy to compute.
        if (messageType == MessageType.Leave)
            return "You leave the conversation.";
        if (messageType == MessageType.Join3rdPerson)
            return $"{entity.description} joins the conversation.";
        if (messageType == MessageType.Leave3rdPerson)
            return $"{entity.description} leaves the conversation.";

        // Format a list of entity names.
        string people = "";
        members.Remove(entity);
        if (members.Count == 0)
            people = "no one";
        else if (members.Count == 1)
            people = members[0].description;
        else if (members.Count == 2)
            people = $"{members[0].description} and {members[1].description}";
        else
        {
            for (int m = 0; m < members.Count; m++)
            {
                people += members[m].description;
                if (m < members.Count - 1)
                {
                    people += ", ";
                    if (m == members.Count - 2)
                        people += "and ";
                }
            }
        }
        members.Add(entity);

        // Message types that require the above list of entity names.
        switch (messageType)
        {
            case MessageType.StartNew:
                return $"You start a conversation with {people}.";
            case MessageType.JoinExisting:
                return $"You join a conversation with {people}.";
            case MessageType.BringTo:
                return $"You bring {people} into the conversation.";
            default:
                return "Nothing happens.";
        }
    }

    public void NewFloor()
    {
        /// <summary>
        /// Pass the floor to a different entity so they can talk.
        /// </summary>

        floor.hasSpoken = true;
        lastFloor = floor;
        List<ElefEntity> notSpoken = new List<ElefEntity>();
        foreach (ElefEntity m in members)
            if (!m.hasSpoken)
                notSpoken.Add(m);

        // If everyone has spoken, set everyone's hasSpoken variable to false to start a new order for conversation.
        if (notSpoken.Count == 0)
        {
            foreach (ElefEntity m in members)
            {
                m.hasSpoken = false;
                if (m != floor)
                    notSpoken.Add(m);
            }
        }
        // Choose an entity at random who has not spoken.
        if (notSpoken.Count > 0)
        {
            int index = UnityEngine.Random.Range(0, notSpoken.Count);
            floor = notSpoken[index];
        }
    }
}
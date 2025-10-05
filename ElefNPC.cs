using OpenAI;
using ReadyPlayerMe.Samples.QuickStart;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.Eventing.Reader;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;
using static System.Collections.Specialized.BitVector32;

[RequireComponent(typeof(NavMeshAgent))]
public class ElefNPC : ElefEntity
{
    /// <summary>
    /// The functionality of an NPC.
    /// </summary>

    // Variables that can be updated in the Unity editor.
    [Header("Navigation")]
    [SerializeField] bool greetPlayer;
    [SerializeField, Tooltip("The probability weight of the NPC performing this action instead of the others")] float playerInterest,
        npcInterest, landmarkInterest, playInterest;
    [SerializeField, Tooltip("The list of landmarks that the NPC may visit")] List<ElefEntity> landmarks;
    [Header("OpenAI")]
    [TextArea(3, 6)] public string descFirstPerson;
    [TextArea(3, 6)] public string descThirdPerson;
    [TextArea(6, 9), Tooltip("A list of pre-scripted alternative responses to various topics. See the pre-scripted dialogue menu to see the topics.")] public List<string> preScriptedResponses;

    // Miscellaneous variables.
    Transform avatar;

    NavMeshAgent nav;
    [HideInInspector] public ElefEntity destination, nextStep;
    bool calculating = false;
    bool following = false, arrived = false, persisting;

    [HideInInspector] public List<ChatMessage> events = new List<ChatMessage>();
    [HideInInspector] public bool stillTalking = false, inConversation = false, isTalking = false;
    float lookX, lookY, lookZ;
    [HideInInspector] public int topic = -1;

    Animator animator;

    // Start is called before the first frame update.
    void Start()
    {
        isNPC = GetComponent<ElefNPC>();
        nav = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        Main();
        Pursue();
    }

    // Update is called once per frame.
    void Update()
    {
        // Set moving animation.
        if (nav.remainingDistance > nav.stoppingDistance)
            animator.SetBool("moving", true);
        else if (nav.velocity.magnitude > 0)
            animator.SetBool("moving", true);
        else
            animator.SetBool("moving", false);
    }

    void CalculateStep()
    {
        /// <summary>
        /// Determine the next pathfinding step and set it as the destination for computation.
        /// </summary>
        
        nextStep = NextStepToDest(destination);
        nav.destination = nextStep.transform.position;
        calculating = true;
    }

    public void OnEntityTeleport(ElefEntity e)
    {
        /// <summary>
        /// When the destination entity or the next step toward it teleports, recalculate the route.
        /// </summary>

        if (e == destination || e == nextStep)
            CalculateStep();
    }

    string ChooseAction()
    {
        /// <summary>
        /// Randomly determines and returns a string indicating what to do next.
        /// </summary>

        float choice = UnityEngine.Random.value * (playerInterest + npcInterest + landmarkInterest + playInterest);

        if (choice <= playerInterest)
            return "player";
        choice -= playerInterest;

        if (choice <= npcInterest)
            return "npc";
        choice -= npcInterest;

        if (choice <= landmarkInterest)
            return "landmark";

        return "play";
    }

    public void NewMessage(string content, string role = "system", bool updateFountainStatus = true)
    {
        /// <summary>
        /// Add an OpenAI chat message of the given role with the given content to the NPC's knowledgebase.
        /// </summary>

        events.Add(new ChatMessage()
        {
            Content = content,
            Role = role
        });

        // This conditional helps prevent the player from using the lever to spam context messages.
        if (updateFountainStatus)
            ElefPlayer.justDisabledFountain = false;
    }

    List<string> SeparateSentences(string str, int maxCharacters)
    {
        /// <summary>
        /// Divides the given string into a list of full-sentence strings, each no longer than the given maximum, then returns that list.
        /// </summary>

        List<string> result = new List<string>();
        string newString = "";
        str = str.Trim();
        int index;

        while (str.Length > 0)
        {
            index = str.Length - 1;
            while (str.Length > maxCharacters)
            {
                newString = str[index] + newString;
                str = str.Remove(index, 1);
                index--;
                while (!".?!".Contains(str[index]))
                {
                    newString = str[index] + newString;
                    str = str.Remove(index, 1);
                    index--;
                }
            }
            result.Add(str.Trim());
            str = newString.Trim();
            newString = "";
        }

        return result;
    }

    async Task GoTo(ElefEntity dest, float persist = 0)
    {
        /// <summary>
        /// Navigate to the given entity and persist within close proximity for the given amount of time.
        /// </summary>

        destination = dest;
        following = true;
        persisting = persist > 0;
        CalculateStep();

        while (destination != null && currentConverse == null)
        {
            if (arrived && !calculating)
            {
                persist -= Time.deltaTime;
                if (persist <= 0)
                    following = false;
            }
            await Task.Yield();
        }

        // If the NPC was interrupted by another entity, stop and begin conversation.
        if (currentConverse != null)
            await InConversation();
        // If the NPC does not persist, wait for a few seconds before ending the task.
        else if (!persisting)
            await DelayOpen(UnityEngine.Random.Range(0f, 5f));
    }

    async Task VisitPlayer()
    {
        /// <summary>
        /// Navigate and talk to the player character.
        /// </summary>

        destination = ElefPlayer.player;
        following = true;
        CalculateStep();

        while (destination != null)
        {
            if ((arrived && !calculating) || currentConverse != null)
            {
                // Check if the NPC was interrupted by another entity.
                if (currentConverse == null)
                    JoinConversation(ElefPlayer.player);
                await InConversation();
            }
            await Task.Yield();
        }
    }

    async Task DelayOpen(float seconds)
    {
        /// <summary>
        /// An asynchronous delay that pauses when the NPC is caught in conversation, then ends when the conversation ends.
        /// </summary>

        Task delay = Master.Delay(seconds);
        while (!delay.IsCompleted && currentConverse == null)
            await Task.Yield();

        // If the NPC was interrupted by another entity, stop and begin conversation.
        if (currentConverse != null)
        {
            destination = null;
            await InConversation();
        }
    }

    public async Task InConversation()
    {
        /// <summary>
        /// The behavior of the NPC during conversation.
        /// </summary>

        // NPCs can only be in one conversation at a time.
        if (!inConversation)
        {
            Debug.Log("Begin conversation");
            inConversation = true;
            destination = null;
            following = false;
            stillTalking = true;
            Task step, waitForPlayer, waitForPlayer2;

            // There must be at least two members in the conversation.
            while (stillTalking && currentConverse.members.Count > 1)
            {
                Debug.Log("Waiting for floor");
                step = WaitForFloor();
                while (!step.IsCompleted && currentConverse.members.Count > 1)
                {
                    // Look at whoever has the floor.
                    lookX = currentConverse.floor.transform.position.x;
                    lookY = transform.position.y;
                    lookZ = currentConverse.floor.transform.position.z;
                    transform.LookAt(new Vector3(lookX, lookY, lookZ));

                    // When the player has the floor but takes too long to speak, whoever had the floor last takes it back.
                    if ((currentConverse.floor == ElefPlayer.player) && (currentConverse.lastFloor == this))
                    {
                        Debug.Log("Waiting for player");
                        waitForPlayer = WaitForPlayer();
                        waitForPlayer2 = Task.WhenAny(waitForPlayer, Master.Delay(10));
                        while (!waitForPlayer2.IsCompleted)
                        {
                            lookX = currentConverse.floor.transform.position.x;
                            lookY = transform.position.y;
                            lookZ = currentConverse.floor.transform.position.z;
                            transform.LookAt(new Vector3(lookX, lookY, lookZ));
                            await Task.Yield();
                        }

                        // When the player takes too long to speak.
                        if (!waitForPlayer.IsCompleted && currentConverse.members.Count > 1)
                        {
                            Debug.Log("Player not talking");
                            foreach (ElefEntity m in currentConverse.members)
                            {
                                if (m.isNPC)
                                    m.isNPC.NewMessage("The user is not talking.");
                            }
                            currentConverse.NewFloor();
                        }
                    }
                    await Task.Yield();
                }

                // When this NPC has the floor.
                if (currentConverse.members.Count > 1)
                {
                    Debug.Log("Speaking");
                    step = Speak();
                    while (!step.IsCompleted && currentConverse.members.Count > 1)
                    {
                        lookX = currentConverse.lastFloor.transform.position.x;
                        lookY = transform.position.y;
                        lookZ = currentConverse.lastFloor.transform.position.z;
                        transform.LookAt(new Vector3(lookX, lookY, lookZ));
                        await Task.Yield();
                    }
                    Debug.Log("Done speaking");
                    if (currentConverse.floor == this)
                        currentConverse.NewFloor();
                    await Task.Yield();
                }
            }

            inConversation = false;
        }

        // Leave the conversation and visit a landmark to socially recharge.
        Debug.Log("Leaving conversation");
        LeaveConversation();
        await GoTo(landmarks[UnityEngine.Random.Range(0, landmarks.Count)], UnityEngine.Random.Range(0f, 30f));
    }

    public async Task WaitForFloor()
    {
        /// <summary>
        /// Wait until this NPC has the floor in a conversation.
        /// </summary>

        while (currentConverse.floor != this)
            await Task.Yield();
    }

    public async Task WaitForPlayer()
    {
        /// <summary>
        /// When the player has the floor in a conversation, wait until they pass the floor to someone else.
        /// </summary>

        while ((currentConverse.floor == ElefPlayer.player) && (currentConverse.members.Count > 1))
            await Task.Yield();
    }

    public async Task Speak(string userInput = "")
    {
        /// <summary>
        /// Generate and communicate a message.
        /// </summary>

        Debug.Log("Speaking");
        // Check if the NPC is already talking.
        if (isTalking)
            print("Extra request denied");
        else
        {
            Debug.Log("Begin talking");
            isTalking = true;
            List<string> content = new List<string>();

            // Check if pre-scripted dialogue is in use.
            if (topic >= 0)
            {
                content.Add(preScriptedResponses[topic]);
                topic = -1;
            }
            else
            {
                // Attempt to generate a response.
                try
                {
                    Debug.Log("Thinking");
                    MessageManager.manager.NewMessage($"{name} is thinking.", true);
                    var output = await Master.GetResponse(events);
                    foreach (ChatChoice choice in output)
                        content.Add(choice.Message.Content);
                    Debug.Log("Done thinking");
                }
                // When the attempt fails.
                catch (Exception error)
                {
                    print(error);
                    await MessageManager.manager.NewMessage($"{name}: Sorry, I can't connect to Open AI right now. Try middle-clicking on us instead to try some pre-scripted dialogue.");
                    isTalking = false;
                    return;
                }
            }

            // Communicate the response.
            Debug.Log(content.Count);
            foreach (string c in content)
            {
                print(c);
                foreach (string section in SeparateSentences(c, 350))
                {
                    NewMessage(section, "assistant");
                    animator.SetTrigger("startTalking");
                    await MessageManager.manager.NewMessage($"{name}: {section}");
                }
                isTalking = false;
            }
        }
    }

    async void Pursue()
    {
        /// <summary>
        /// A continuous asynchronous method that manages pathfinding.
        /// </summary>

        while (true)
        {
            arrived = false;

            // Allow time to compute the route.
            if (calculating)
            {
                await Master.Delay(0.5f);
                calculating = false;
            }

            // When there is no destination, navigate to oneself instead.
            if (destination == null)
                nav.destination = transform.position;
            else
            {
                // When the destination is in the same zone, the route is simple.
                if (zone == destination.zone)
                    nav.destination = destination.transform.position;

                // When the NPC arrives where it is going.
                if (nav.remainingDistance <= nav.stoppingDistance)
                {
                    // Clear velocity and look where indicated.
                    nav.velocity = Vector3.zero;
                    lookX = destination.lookPoint.transform.position.x;
                    lookY = transform.position.y;
                    lookZ = destination.lookPoint.transform.position.z;
                    transform.LookAt(new Vector3(lookX, lookY, lookZ));

                    // Arrival at the destination.
                    if (nextStep == destination)
                    {
                        arrived = true;
                        if (!following)
                        {
                            destination = null;
                            nextStep = null;
                        }
                    }
                    // Arrival at a door.
                    else if (nextStep.interactable.action == Interact.Interaction.Door)
                    {
                        Teleport(nextStep);
                        CalculateStep();
                    }
                }
            }
            await Task.Yield();
        }
    }

    async void Main()
    {
        /// <summary>
        /// The main behavior of the NPC.
        /// </summary>

        // Wait until the player is ready.
        while (!ElefPlayer.ready)
            await Task.Yield();

        // Greet the player if instructed to.
        if (greetPlayer)
        {
            await DelayOpen(3);
            await VisitPlayer();
        }
        else
            await DelayOpen(UnityEngine.Random.Range(0f, 15f));

        int destChoice;
        while (true)
        {
            // Wait until the NPC is not in a conversation.
            while (inConversation)
                await Task.Yield();

            // Choose what to do next and take action.
            switch (ChooseAction())
            {
                case "player":
                    await VisitPlayer();
                    break;
                case "npc":
                    Master.npcs.Remove(this);
                    destChoice = UnityEngine.Random.Range(0, Master.npcs.Count);
                    destination = Master.npcs[destChoice];
                    Master.npcs.Add(this);
                    await GoTo(destination, UnityEngine.Random.Range(0f, 60f));
                    break;
                case "landmark":
                    await GoTo(landmarks[UnityEngine.Random.Range(0, landmarks.Count)], UnityEngine.Random.Range(0f, 60f));
                    break;
                case "play":
                    destChoice = UnityEngine.Random.Range(0, landmarks.Count);
                    await GoTo(landmarks[destChoice]);
                    animator.SetInteger("playType", UnityEngine.Random.Range(1, 4));
                    await DelayOpen(UnityEngine.Random.Range(5f, 25f));
                    animator.SetInteger("playType", 0);
                    break;
                default:
                    Debug.LogWarning("Action not known");
                    break;
            }
        }
    }
}
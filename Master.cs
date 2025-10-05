using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using OpenAI;
using System.Threading.Tasks;
using System.Reflection;
using TMPro;

public class Master : MonoBehaviour
{
    /// <summary>
    /// Manages the entire game and stores most global variables.
    /// </summary>

    // Global variables.
    public static float mouseSensitivity = 2, defSensitivity = 2,
        volume = 1, defVolume = 1;
    public static bool tutorial = true, defTutorial = true;
    public static OpenAIApi openAiManager;
    public static string apiKey;
    public static Dictionary<int, int> bias = new Dictionary<int, int>();
    public static List<ElefNPC> npcs = new List<ElefNPC>();
    public static List<ElefEntity> zoneLinks = new List<ElefEntity>();

    // Variables pertaining to OpenAI that can be updated in the Unity editor.
    [Tooltip("When set to true, the NPCs will be granted context through system messages to guide what they say to the player.")] public bool provideContext = true;
    [TextArea(3, 6), Tooltip("The first context message for the NPCs, provided provideContext is set to true.")] public string introduction;
    [TextArea(3, 6), Tooltip("The last context message for the NPCs, provided provideContext is set to true.")] public string context;

    // Miscellaneous variables.
    public Dictionary<GameObject, float> lifespan = new Dictionary<GameObject, float>();
    float time;
    List<GameObject> objects = new List<GameObject>();
    string description;

    // Start is called before the first frame update.
    void Start()
    {
        openAiManager = new OpenAIApi(apiKey);

        // Remove tokens corresponding to newline characters because the line spacing is too wide; -100 means it should not be used.
        bias.Clear();
        bias.Add(271, -100);
        bias.Add(382, -100);
        bias.Add(627, -100);
        bias.Add(1980, -100);
        bias.Add(2268, -100);
        bias.Add(2355, -100);
        bias.Add(4815, -100);
        bias.Add(19124, -100);

        // Keep track of any NPCs in play.
        npcs.Clear();
        foreach (ElefNPC npc in FindObjectsOfType<ElefNPC>())
            npcs.Add(npc);

        // Zones are separate regions within the gameplay setting, including the outdoors and the individual houses. Zone links serve as waypoints that the NPCs use to navigate from zone to zone. The only zone links are doors.
        zoneLinks.Clear();
        foreach (ElefEntity door in FindObjectsOfType<ElefEntity>())
            if (door.interactable.action == Interact.Interaction.Door)
                zoneLinks.Add(door);

        // Provide context for the NPCs, including but not limited to information about themselves and each other.
        foreach (ElefNPC npc in npcs)
        {
            description = $"{introduction} {npc.descFirstPerson}";
            foreach (ElefNPC other in npcs)
                if (npc != other)
                    description += $" {other.descThirdPerson}";
            description += $" {context}";
            npc.NewMessage(description);
        }
    }
    
    // Update is called once per frame.
    void Update()
    {
        // Update lifespans and destroy expired objects, namely the projectiles and particles emitted by the fountain.
        time = Time.deltaTime;
        objects.Clear();
        foreach (GameObject item in lifespan.Keys)
            objects.Add(item);
        foreach (GameObject item in objects)
        {
            lifespan[item] -= time;
            if (lifespan[item] <= 0)
            {
                // The projectiles explode into particles when destroyed.
                if (item.GetComponent<Emitter>())
                    item.GetComponent<Emitter>().explode = true;
                Destroy(item);
                lifespan.Remove(item);
            }
        }

        // Update background music according to the volume setting.
        GetComponent<AudioSource>().volume = volume;
    }

    // The game uses this method to navigate between its individual "scenes," including the title menu and the gameplay.
    public void GoToScene(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
    }

    public void OpenLink(string url)
    {
        Application.OpenURL(url);
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public static void SetAPIKey(TMP_Text text)
    {
        apiKey = text.text;
    }

    public static async Task Delay(float seconds)
    {
        /// <summary>
        /// An asynchronous delay that pauses when the gameplay is paused.
        /// </summary>

        while (seconds > 0)
        {
            if (!ElefPlayer.paused)
                seconds -= Time.deltaTime;
            await Task.Yield();
        }
    }

    public static async Task<List<ChatChoice>> GetResponse(List<ChatMessage> context)
    {
        /// <summary>
        /// Receives a response from OpenAI with the given context messages, then returns the response.
        /// </summary>

        var request = new CreateChatCompletionRequest()
        {
            // As mentioned above, bias is used to remove newline characters.
            Model = "gpt-4-turbo",
            Messages = context,
            LogitBias = bias
        };
        Debug.Log("Prompt sent");
        try
        {
            var output = await openAiManager.CreateChatCompletion(request);
            Debug.Log("Response received");
            return output.Choices;
        }
        catch (Exception error)
        {
            Debug.Log(error);
            return null;
        }
    }
}
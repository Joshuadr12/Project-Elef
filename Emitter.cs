using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Emitter : MonoBehaviour
{
    /// <summary>
    /// Emits, or creates, instances of a given object at a given frequency.
    /// </summary>

    // Variables that can be updated in the Unity editor.
    [SerializeField] GameObject obj;
    [SerializeField] float frequency = 1;
    [SerializeField, Tooltip("The x-value is the radius for random location.")] Vector2 offset;
    [SerializeField] Vector2 velocity;
    [SerializeField, Tooltip("The lifespan of the emitted object in seconds.")] float lifespan = 5;
    [SerializeField, Tooltip("The number of instances to emit when this object is destroyed.")] int explosion;

    // Miscellaneous variables.
    float timer = 0;
    [HideInInspector] public bool explode = false;

    Master master;

    // Start is called before the first frame update.
    void Start()
    {
        master = FindObjectOfType<Master>();
    }

    // Update is called once per frame.
    void Update()
    {
        // Manage the frequency for emitting.
        timer += Time.deltaTime;
        while (timer >= frequency)
        {
            Emit();
            timer -= frequency;
        }
    }

    void Emit()
    {
        // Instantiation
        GameObject newObject = Instantiate(obj, transform.position, Quaternion.identity);

        // Position
        float angle = Random.value * Mathf.PI * 2;
        float offX = offset.x * Mathf.Cos(angle);
        float offZ = offset.x * Mathf.Sin(angle);
        newObject.transform.Translate(offX, offset.y, offZ);

        // Launch
        float velX = velocity.x * Mathf.Cos(angle);
        float velZ = velocity.x * Mathf.Sin(angle);
        newObject.GetComponent<Rigidbody>().AddForce(velX, velocity.y, velZ);

        // Manage the lifespan of the object.
        master.lifespan.Add(newObject, lifespan);
    }

    private void OnDestroy()
    {
        // If explosion is set greater than 0, this object will "explode" when destroyed, emitting that number of instances.
        while (explosion > 0 && explode)
        {
            Emit();
            explosion--;
        }
    }
}
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Boundary : MonoBehaviour
{
    /// <summary>
    /// Used around the perimiter of the playable area to prevent the player from exploring too far.
    /// </summary>

    private void OnCollisionEnter(Collision collision)
    {
        // Sends a message when the player collides.
        if (collision.gameObject.GetComponent<ElefPlayer>() != null)
            MessageManager.manager.NewMessage("You cannot explore beyond this point.", true);
    }
}
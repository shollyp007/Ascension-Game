using UnityEngine;

namespace Ascension
{
    // Marks an object the player can "look at". Needs a Collider.
    public class GazeTarget : MonoBehaviour
    {
        public string id = "target";
        [HideInInspector] public bool isGazed;
    }
}

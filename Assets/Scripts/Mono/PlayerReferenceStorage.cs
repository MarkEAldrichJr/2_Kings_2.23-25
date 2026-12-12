using Unity.Entities;
using UnityEngine;

namespace Mono
{
    public class PlayerReferenceStorage : MonoBehaviour
    {
        [Header("Game Objects")]
        [SerializeField] private GameObject playerCamera;
        
        public GameObject GetPlayerCamera => playerCamera;

        //Set at runtime when the player spawns; entities can't be saved with the object.
        [System.NonSerialized] public Entity OrbitCamera;
        [System.NonSerialized] public Entity Character;
        [System.NonSerialized] public Entity Player;
    }
}

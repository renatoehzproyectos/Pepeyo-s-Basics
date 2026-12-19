using UnityEngine;
using UnityEngine.AI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Added by the mod runtime to every character that walks with a NavMeshAgent. The game scripts set agent.speed to
    /// absolute values all the time, so this multiplies whatever they chose after they ran (LateUpdate). It gives every
    /// character a "Speed multiplier" property without touching the original movement code.
    /// </summary>
    [DisallowMultipleComponent]
    public class ModSpeedScale : MonoBehaviour
    {
        public const string Key = "ModSpeedScale.scale";

        [Expose("Speed multiplier", Min = 0f, Max = 10f, Group = "Movement")]
        public float scale = 1f;

        private NavMeshAgent agent;
        private float baseSpeed, applied;
        private bool has;

        private void OnEnable() { agent = GetComponent<NavMeshAgent>(); has = false; }

        private void LateUpdate()
        {
            if (agent == null || !agent.enabled) { has = false; return; }
            if (!has || !Mathf.Approximately(agent.speed, applied)) { baseSpeed = agent.speed; has = true; }   // the game chose a new speed
            applied = baseSpeed * scale;
            agent.speed = applied;
        }

        /// <summary>Adds the component to a character if it has an agent. Returns true when present afterwards.</summary>
        public static bool Ensure(GameObject go)
        {
            if (go == null || go.GetComponent<NavMeshAgent>() == null) return false;
            if (go.GetComponent<ModSpeedScale>() == null) go.AddComponent<ModSpeedScale>();
            return true;
        }
    }
}

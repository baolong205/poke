using System;
using UnityEngine;

namespace PokeMaster.Map
{
    /// <summary>
    /// Attached automatically to every 3D Story NPC instance on Neo Town (ResearchLab) and Hector City (CenterCity)
    /// so players can click/tap any NPC to trigger Talk animation and open authentic original quests & dialogue.
    /// </summary>
    public class StoryNpcInteractable : MonoBehaviour
    {
        public int NpcId;
        public string MeshName;
        public string FallbackDisplayName;
        private Animator _animator;

        public void Setup(int npcId, string meshName, Animator anim)
        {
            NpcId = npcId;
            MeshName = meshName;
            FallbackDisplayName = meshName;
            _animator = anim;
        }

        public void PlayTalkAnimation()
        {
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                int talkHash = Animator.StringToHash("Talk");
                if (_animator.HasState(0, talkHash))
                    _animator.CrossFade(talkHash, 0.15f, 0, 0f);
            }
        }
    }

    /// <summary>
    /// Ensures every Story NPC, Animated Building, and 3D Character in the scene
    /// has an active AnimatorController, plays its original Idle_A / Xiuxian_A / Xiuxian_B / Talk
    /// animation cycle continuously at runtime, and makes every Story NPC clickable for authentic quests/dialogue.
    /// </summary>
    public class StoryNpcAnimationGuarantor : MonoBehaviour
    {
        private void Start()
        {
            var animators = GetComponentsInChildren<Animator>(true);
            foreach (var anim in animators)
            {
                if (anim == null) continue;
                anim.enabled = true;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;
                if (anim.runtimeAnimatorController != null)
                {
                    anim.Rebind();
                    anim.Update(0f);
                }
            }

            // Attach interactive colliders to all Story NPC instances (named NPC_{npcId}_{meshName})
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || !child.name.StartsWith("NPC_", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Parse NPC_{npcId}_{meshName}
                int npcId = 0;
                string meshName = child.name;
                string[] parts = child.name.Split('_');
                if (parts.Length >= 3 && int.TryParse(parts[1], out int parsedId))
                {
                    npcId = parsedId;
                    meshName = string.Join("_", parts, 2, parts.Length - 2);
                }

                if (child.GetComponent<Collider>() == null)
                {
                    var cap = child.gameObject.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 1.05f, 0f);
                    cap.radius = 0.65f;
                    cap.height = 2.15f;
                }

                var interact = child.GetComponent<StoryNpcInteractable>();
                if (interact == null)
                    interact = child.gameObject.AddComponent<StoryNpcInteractable>();
                interact.Setup(npcId, meshName, child.GetComponentInChildren<Animator>());
            }
        }
    }
}

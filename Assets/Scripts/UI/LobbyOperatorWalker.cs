using System.Linq;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Drives the centerpiece operator in the Main Menu lobby: continuous slow-motion tactical rifle
    /// walk cycle in place, two-handed rifle grip alignment, and subtle road texture scrolling.
    /// </summary>
    public class LobbyOperatorWalker : MonoBehaviour
    {
        public Animator animator;
        public Transform weaponHolder;
        public Renderer roadRenderer;
        public float walkAnimSpeed = 0.72f;
        public float moveZ = 0.52f;
        public float roadScrollSpeed = 0.14f;

        Transform _handR;
        Transform _handL;
        Material _roadMatInstance;
        float _roadOffsetY;

        void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);

            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.speed = walkAnimSpeed;
            }

            _handR = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ValveBiped.Bip01_R_Hand");
            _handL = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ValveBiped.Bip01_L_Hand");

            if (roadRenderer != null)
                _roadMatInstance = roadRenderer.material;
        }

        void Update()
        {
            if (animator != null)
            {
                animator.speed = walkAnimSpeed;
                animator.SetFloat("MoveX", 0f);
                animator.SetFloat("MoveZ", moveZ);
                animator.SetBool("Crouch", false);
                animator.SetBool("IsDead", false);
            }

            if (_roadMatInstance != null)
            {
                _roadOffsetY = Mathf.Repeat(_roadOffsetY + roadScrollSpeed * Time.unscaledDeltaTime, 1f);
                _roadMatInstance.SetTextureOffset("_BaseMap", new Vector2(0f, _roadOffsetY));
            }
        }

        void LateUpdate()
        {
            if (weaponHolder == null || _handR == null) return;

            Vector3 aimDir = transform.forward;
            if (_handL != null)
            {
                Vector3 span = _handL.position - _handR.position;
                if (span.sqrMagnitude > 0.002f)
                    aimDir = Vector3.Slerp(transform.forward, span.normalized, 0.55f).normalized;
            }

            weaponHolder.position = _handR.position + transform.up * -0.02f + aimDir * 0.06f;
            weaponHolder.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
        }
    }
}

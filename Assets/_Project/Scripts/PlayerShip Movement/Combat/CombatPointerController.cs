using DG.Tweening;
using TGS;
using UnityEngine;
using UnityEngine.InputSystem;
using _Project.Scripts.Fleet;

namespace _Project.Scripts.PlayerShip_Movement.Combat
{
    public class CombatPointerController : MonoBehaviour
    {
        [Header("Terrain Grid System")]
        [SerializeField] private TerrainGridSystem tgs;

        [Header("Pointer Visual")]
        [SerializeField] private GameObject pointerPrefab;
        [SerializeField, Range(0.5f, 10f)] private float fadeDuration = 0.8f;
        [SerializeField] private float dropHeight = 15f;
        [SerializeField] private float dropDuration = 0.8f;
        [SerializeField] private Ease dropEase = Ease.OutBounce;

        [Header("Move Plane")]
        [SerializeField] private float planeHeight = 0f;

        private GameObject currentPointer;

        private void Awake()
        {
            if (pointerPrefab == null)
                Debug.LogError("CombatPointerController: pointerPrefab is missing!");
        }

        private void Start()
        {
            if (tgs == null)
                tgs = TerrainGridSystem.instance;

            // Move orders no longer come from the grid; right-click is read in Update.
        }

        private void Update()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null)
                return;

            if (!mouse.rightButton.wasPressedThisFrame)
                return;

            // Hit a flat plane at planeHeight. Raycast returns false if parallel or behind the camera.
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(Vector3.up, new Vector3(0f, planeHeight, 0f));
            if (!plane.Raycast(ray, out float enter) || enter <= 0f)
                return;

            IssueMove(ray.GetPoint(enter));
        }

        private void IssueMove(Vector3 targetPos)
        {
            // Clean up previous pointer
            if (currentPointer != null)
                Destroy(currentPointer);

            // Spawn pointer above
            Vector3 spawnPos = targetPos + Vector3.up * dropHeight;
            currentPointer = Instantiate(pointerPrefab, spawnPos, Quaternion.identity);

            // Face camera horizontally
            if (Camera.main != null)
            {
                currentPointer.transform.LookAt(Camera.main.transform.position + Vector3.up * 2f);
                currentPointer.transform.rotation = Quaternion.Euler(0, currentPointer.transform.eulerAngles.y, 0);
            }

            // Drop animation
            currentPointer.transform
                .DOMoveY(targetPos.y + 1f, dropDuration)
                .SetEase(dropEase)
                .OnComplete(() =>
                {
                    // === UPDATED: Use Fleet System instead of single ship ===
                    if (FleetGovernor.Instance != null)
                        FleetGovernor.Instance.OrderMove(targetPos);
                    else
                        Debug.LogWarning("[CombatPointer] FleetGovernor not found.");

                    // Fade out and destroy pointer
                    var rend = currentPointer.GetComponentInChildren<Renderer>();
                    if (rend != null)
                    {
                        rend.material.DOFade(0f, fadeDuration)
                            .OnComplete(() => Destroy(currentPointer));
                    }
                    else
                    {
                        Destroy(currentPointer, fadeDuration);
                    }
                });
        }
    }
}
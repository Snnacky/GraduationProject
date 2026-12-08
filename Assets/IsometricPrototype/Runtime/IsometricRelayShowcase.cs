using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace IsometricPrototype
{
    /// <summary>
    /// Interactive Relay J1 prototype controller for Isometric25DPrototype.
    /// Press E near the relay in Play Mode to toggle live between Online (connected cyan network)
    /// and Isolated (cut amber isolator, offline downstream conduits, revoked Door D1, local-alert Camera C1).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IsometricRelayShowcase : MonoBehaviour
    {
        [Header("State")]
        [SerializeField] private IsometricArtCatalog catalog;
        [SerializeField] private bool isConnected = true;
        [SerializeField] private bool facingSE = true;
        [SerializeField] private float interactRadius = 1.25f;

        [Header("Scene References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private SpriteRenderer relayRenderer;
        [SerializeField] private IsometricDoorShowcase doorD1;
        [SerializeField] private SpriteRenderer cameraC1Renderer;
        [SerializeField] private SpriteRenderer controllerRenderer;
        [SerializeField] private SpriteRenderer gatewayRenderer;
        [SerializeField] private SpriteRenderer dataTerminalRenderer;
        [SerializeField] private SpriteRenderer exitRenderer;
        [SerializeField] private SpriteRenderer cameraRiserRenderer;
        [SerializeField] private GameObject cutIsolatorObject;
        [SerializeField] private IsometricPulseAnimator alarmPulse;

        [Header("Downstream Conduit Tilemap Cells")]
        [SerializeField] private Tilemap conduitTilemap;
        [SerializeField] private Vector3Int[] downstreamCells;
        [SerializeField] private int[] downstreamMasks;

        private void Start()
        {
            ApplyNetworkState();
        }

        private void Update()
        {
            if (playerTransform == null)
            {
                return;
            }

            if (WasInteractPressed() && Vector2.Distance(playerTransform.position, transform.position) <= interactRadius)
            {
                isConnected = !isConnected;
                ApplyNetworkState();
                Debug.Log("[IsometricRelayShowcase] Relay J1 toggled -> " + (isConnected ? "CONNECTED (Online)" : "DISCONNECTED (Isolated)"));
            }
        }

        public void ApplyNetworkState()
        {
            if (catalog == null)
            {
                return;
            }

            // Relay sprite
            if (relayRenderer != null && catalog.Relays != null && catalog.Relays.Length >= 4)
            {
                int baseIdx = facingSE ? 0 : 2;
                relayRenderer.sprite = catalog.Relays[baseIdx + (isConnected ? 0 : 1)];
            }

            // Cut Isolator visibility
            if (cutIsolatorObject != null)
            {
                cutIsolatorObject.SetActive(!isConnected);
            }

            // Downstream conduit tiles swap between Online Cyan and Offline Dark Steel
            if (conduitTilemap != null && downstreamCells != null && downstreamMasks != null)
            {
                Tile[] palette = isConnected ? catalog.ConduitOnlineTiles : catalog.ConduitOfflineTiles;
                if (palette != null && palette.Length >= 16)
                {
                    int count = Mathf.Min(downstreamCells.Length, downstreamMasks.Length);
                    for (int i = 0; i < count; i++)
                    {
                        int mask = Mathf.Clamp(downstreamMasks[i], 0, 15);
                        conduitTilemap.SetTile(downstreamCells[i], palette[mask]);
                    }
                }
            }

            // Camera wall riser swaps online/offline
            if (cameraRiserRenderer != null && catalog.ConduitExtras != null && catalog.ConduitExtras.Length >= 6)
            {
                cameraRiserRenderer.sprite = catalog.ConduitExtras[isConnected ? 4 : 5];
            }

            // Door D1: Online -> Open (authorized), Isolated -> Closed (revoked)
            if (doorD1 != null)
            {
                doorD1.SetState(isConnected ? IsometricDoorShowcase.StateOpen : IsometricDoorShowcase.StateClosed);
                doorD1.SetManualToggleEnabled(isConnected);
            }

            // Camera C1: ReadOnly (2) when online, Alert (3) when isolated local monitoring
            if (cameraC1Renderer != null && catalog.Cameras != null && catalog.Cameras.Length >= 4)
            {
                cameraC1Renderer.sprite = catalog.Cameras[isConnected ? 2 : 3];
            }

            // Gateway & Controller
            if (gatewayRenderer != null && catalog.Gateways != null && catalog.Gateways.Length >= 4)
            {
                gatewayRenderer.sprite = catalog.Gateways[isConnected ? 1 : 0];
            }
            if (controllerRenderer != null && catalog.Controllers != null && catalog.Controllers.Length >= 4)
            {
                controllerRenderer.sprite = catalog.Controllers[isConnected ? 1 : 0];
            }

            // Data Terminal & Exit Checkpoint
            if (dataTerminalRenderer != null && catalog.DataTerminals != null && catalog.DataTerminals.Length >= 8)
            {
                dataTerminalRenderer.sprite = catalog.DataTerminals[4 + (isConnected ? 0 : 1)]; // SW: Waiting vs Uploading
            }
            if (exitRenderer != null && catalog.ExitCheckpoints != null && catalog.ExitCheckpoints.Length >= 2)
            {
                exitRenderer.sprite = catalog.ExitCheckpoints[isConnected ? 0 : 1]; // NESW Inactive vs Active
            }

            // Alarm pulse stops propagating upstream when isolated
            if (alarmPulse != null)
            {
                alarmPulse.SetActive(isConnected);
            }
        }

        private static bool WasInteractPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                return kb.eKey.wasPressedThisFrame;
            }
            return Input.GetKeyDown(KeyCode.E);
        }
    }
}

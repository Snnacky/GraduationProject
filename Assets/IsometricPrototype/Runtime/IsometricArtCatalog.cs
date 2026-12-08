using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace IsometricPrototype
{
    /// <summary>
    /// Typed asset registry for all sliced 2:1 isometric V3 sprites and Tilemap tiles.
    /// Populated automatically by IsometricArtV3Importer.
    /// </summary>
    [CreateAssetMenu(menuName = "IsometricPrototype/Isometric Art Catalog", fileName = "IsometricArtCatalog")]
    public sealed class IsometricArtCatalog : ScriptableObject
    {
        [Header("Tilemap Tiles")]
        public Tile[] FloorTiles = Array.Empty<Tile>();
        public Tile[] WallFullTiles = Array.Empty<Tile>();
        public Tile[] WallLowTiles = Array.Empty<Tile>();
        public Tile[] WallDetailTiles = Array.Empty<Tile>();
        public Tile[] ConduitOnlineTiles = Array.Empty<Tile>();
        public Tile[] ConduitOfflineTiles = Array.Empty<Tile>();
        public Tile[] DecalTiles = Array.Empty<Tile>();

        [Header("Conduit Extras, Pulse & Shadows")]
        public Sprite[] ConduitExtras = Array.Empty<Sprite>();
        public Sprite[] SignalPulseFrames = Array.Empty<Sprite>();
        public Sprite[] Shadows = Array.Empty<Sprite>();

        [Header("Security Doors (Composite & 3-Layer Depth Sorting)")]
        [Tooltip("0..3 = NE-SW (Closed, HalfOpen, Open, Locked); 4..7 = NW-SE")]
        public Sprite[] DoorComposite = Array.Empty<Sprite>();
        [Tooltip("0..3 = BackFrame, 4..7 = Panels, 8..11 = FrontJamb")]
        public Sprite[] DoorNeswLayers = Array.Empty<Sprite>();
        [Tooltip("0..3 = BackFrame, 4..7 = Panels, 8..11 = FrontJamb")]
        public Sprite[] DoorNwseLayers = Array.Empty<Sprite>();

        [Header("Dual-Axis Gameplay Devices")]
        [Tooltip("0..3 = SE (Active, Paused, ReadOnly, Alert); 4..7 = SW")]
        public Sprite[] Cameras = Array.Empty<Sprite>();
        [Tooltip("0..3 = SE (Online, Transmitting, Offline, Alert); 4..7 = SW")]
        public Sprite[] Gateways = Array.Empty<Sprite>();
        [Tooltip("0 = SE Connected, 1 = SE Disconnected, 2 = SW Connected, 3 = SW Disconnected")]
        public Sprite[] Relays = Array.Empty<Sprite>();
        [Tooltip("0..3 = SE (Standby, Receiving, Alert, Offline); 4..7 = SW")]
        public Sprite[] Controllers = Array.Empty<Sprite>();
        [Tooltip("0..3 = SE (Idle, Connected, Registering, Offline); 4..7 = SW")]
        public Sprite[] MaintenanceTerminals = Array.Empty<Sprite>();
        [Tooltip("0..3 = SE (Waiting, Uploading, Completed, Unpowered); 4..7 = SW")]
        public Sprite[] DataTerminals = Array.Empty<Sprite>();
        [Tooltip("0 = NESW Inactive, 1 = NESW Active, 2 = NWSE Inactive, 3 = NWSE Active")]
        public Sprite[] ExitCheckpoints = Array.Empty<Sprite>();

        [Header("Tall Scene Props (256x320, Pivot 0.5, 0.20)")]
        [Tooltip("0..3 = ServerRacks (SE, SW, Alert SE, Offline SW); 4..5 = PowerCabinets; 6 = JunctionBox; 7 = CableCrate")]
        public Sprite[] Props = Array.Empty<Sprite>();
    }
}

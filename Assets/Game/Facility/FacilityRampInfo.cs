using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// One ramp as its gauge above the door shows it: the stable ramp number (1-based, the dock slot), the door's world
    /// position, whether a truck stands there or is backing onto it, the docked truck's load 0..1, and whether that truck
    /// is still backing on (the UI's FacilityHudRamp carries the same fields).
    /// Presentation data from the truck yard; the HUD adapter passes it on to the UI.
    /// </summary>
    public readonly struct FacilityRampInfo
    {
        public FacilityRampInfo(int number, Vector3 doorWorldPosition, bool hasTruck, float loadProgress, bool docking, bool waiting = false)
        {
            Waiting = waiting;
            Number = number;
            DoorWorldPosition = doorWorldPosition;
            HasTruck = hasTruck;
            LoadProgress = loadProgress < 0f ? 0f : loadProgress > 1f ? 1f : loadProgress;
            Docking = docking;
        }

        /// <summary>1-based ramp number; slot 1 is the westmost starter ramp.</summary>
        public int Number { get; }

        /// <summary>The door on the dock face at the ramp's centre, at the door's top.</summary>
        public Vector3 DoorWorldPosition { get; }

        /// <summary>A truck stands at the ramp (loading or loaded) or is backing onto it.</summary>
        public bool HasTruck { get; }

        /// <summary>0..1 of the docked truck's load; 0 without one.</summary>
        public float LoadProgress { get; }

        /// <summary>A truck is performing the docking manoeuvre onto this ramp.</summary>
        public bool Docking { get; }

        /// <summary>The player's own truck stands there and waits for work.</summary>
        public bool Waiting { get; }
    }
}

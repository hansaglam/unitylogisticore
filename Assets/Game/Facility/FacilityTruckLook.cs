using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>Where a part can be hung on the truck's cab.</summary>
    public enum FacilityTruckSpot
    {
        /// <summary>Lights on the roof, over the fairing's front edge.</summary>
        RoofLights = 0,

        /// <summary>Over the windshield.</summary>
        SunVisor = 1,

        /// <summary>Before the grille and the bumper.</summary>
        FrontGuard = 2,

        /// <summary>The number plate on the bumper.</summary>
        FrontPlate = 3,

        /// <summary>Along the steps under the doors, left and right.</summary>
        SideLeft = 4,
        SideRight = 5
    }

    /// <summary>
    /// What of a truck's look can change on its own (2 January 2027, the owner: later players shall make their truck their own,
    /// docs/design/yol-haritasi-fikirler.md): its paint (<see cref="FacilityTruckView.SetCabPaint"/>), the stripes on its
    /// trailer (<see cref="FacilityTruckView.SetLivery"/>), its rims and the parts hung on it. None of it needs another truck
    /// model. Looks only: nothing here makes a truck faster or earn more, and what a player owns is the backend's to say.
    /// </summary>
    public static class FacilityTruckLook
    {
        /// <summary>The rims painted so far; 0 is the truck's own.</summary>
        public const int RimCount = 3;

        /// <summary>How far rims <paramref name="rim"/> lie from the truck's own on the painted sheet, in texture space.</summary>
        public static Vector2 RimOffset(int rim)
        {
            switch (rim)
            {
                case 1: return new Vector2(42f / 2048f, -200f / 2048f);
                case 2: return new Vector2(178f / 2048f, -200f / 2048f);
                default: return Vector2.zero;
            }
        }

        /// <summary>A spot in the cab's own space (front −Z, metres), on the cab's surface.</summary>
        public static Vector3 Spot(FacilityTruckSpot spot)
        {
            switch (spot)
            {
                case FacilityTruckSpot.RoofLights: return new Vector3(0f, 3.7f, 0.3f);
                case FacilityTruckSpot.SunVisor: return new Vector3(0f, 3.26f, -0.7f);
                case FacilityTruckSpot.FrontGuard: return new Vector3(0f, 0.9f, -1.2f);
                case FacilityTruckSpot.FrontPlate: return new Vector3(0f, 0.68f, -1.2f);
                case FacilityTruckSpot.SideLeft: return new Vector3(-1.24f, 0.66f, 0.62f);
                default: return new Vector3(1.24f, 0.66f, 0.62f);
            }
        }
    }
}

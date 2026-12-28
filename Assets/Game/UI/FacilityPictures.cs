using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The five painted pictures of the Facility panel (28 Dec): what can be built and who can be hired. Each is cut to
    /// the shape of its place; a picture that is not there is null and the card shows its icon.
    /// </summary>
    public static class FacilityPictures
    {
        public const string Folder = "Facility/";

        public const string Ramp = "ramp";
        public const string ColdRoom = "cold_room";
        public const string Worker = "worker";
        public const string Operator = "operator";
        public const string Manager = "manager";

        public static readonly string[] All = { Ramp, ColdRoom, Worker, Operator, Manager };

        public static string OfStructure(string structureType)
        {
            switch (structureType)
            {
                case FacilityBuildTypes.ExtraRamp:
                    return Ramp;
                case FacilityBuildTypes.ColdRoom:
                    return ColdRoom;
                default:
                    return string.Empty;
            }
        }

        public static string OfRole(string role)
        {
            switch (role)
            {
                case FacilityStaffRoles.Worker:
                    return Worker;
                case FacilityStaffRoles.Operator:
                    return Operator;
                case FacilityStaffRoles.Manager:
                    return Manager;
                default:
                    return string.Empty;
            }
        }

        public static Texture2D Get(string picture)
        {
            return string.IsNullOrEmpty(picture) ? null : Resources.Load<Texture2D>(Folder + picture);
        }
    }
}

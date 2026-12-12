using UnityEngine;

namespace LogistiCore.Map
{
    public sealed class MapCityMarker : MonoBehaviour
    {
        [SerializeField] string cityId;

        public string CityId => cityId;

        /// <summary>Sets the city at run time (the marker layer's İ2 completion: old ids and copied markers).</summary>
        internal void Assign(string id)
        {
            cityId = id ?? "";
        }
    }
}

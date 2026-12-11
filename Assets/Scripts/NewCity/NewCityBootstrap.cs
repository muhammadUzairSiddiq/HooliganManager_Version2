using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Entry point of NewCity_Persistent: quality tier and lighting are applied in Awake by their own
    /// components; this loads the first area. A travel map (later) sets <see cref="RequestedStartArea"/>
    /// before it opens the persistent scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NewCityBootstrap : MonoBehaviour
    {
        [SerializeField] AreaLoader loader;
        [SerializeField] CityAreaId startArea = CityAreaId.A1_MarketStreet;

        public static CityAreaId RequestedStartArea = CityAreaId.None;

        public void Configure(AreaLoader areaLoader, CityAreaId first) { loader = areaLoader; startArea = first; }

        void Start()
        {
            var id = RequestedStartArea != CityAreaId.None ? RequestedStartArea : startArea;
            RequestedStartArea = CityAreaId.None;
            if (!loader) loader = AreaLoader.Instance;
            if (loader) loader.Load(id);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>Harbourne areas (City_Layout_Design.md section 3). One area scene is loaded at a time.</summary>
    public enum CityAreaId
    {
        None = 0,
        A1_MarketStreet = 1,
        A2_StadiumQuarter = 2,
        A3_CivicSquare = 3,
        A4_RailwayStationYard = 4,
        A5_Seafront = 5,
        A6_NorthEnd = 6,
        A7_EastDocks = 7,
        A8_OldTown = 8,
    }

    /// <summary>Static facts about each area: scene, display name and measured size from the design.</summary>
    public static class CityAreaCatalog
    {
        public const string PersistentScene = "NewCity_Persistent";
        public const string SceneFolder = "Assets/NewCity/Scenes/";

        public readonly struct Entry
        {
            public readonly CityAreaId Id;
            public readonly string Code, Scene, DisplayName, Role;
            public readonly Vector2 Size;
            public Entry(CityAreaId id, string code, string scene, string name, Vector2 size, string role)
            { Id = id; Code = code; Scene = scene; DisplayName = name; Size = size; Role = role; }
            public string ScenePath => SceneFolder + Scene + ".unity";
            /// <summary>23 Dec: companion scene with the heavy visual-only content (combined meshes, backdrop ring, light pools), loaded after the core scene (stream-split).</summary>
            public string VisualScene => Scene + "_Visual";
            public string VisualPath => SceneFolder + VisualScene + ".unity";
        }

        static readonly Entry[] entries =
        {
            new Entry(CityAreaId.A1_MarketStreet, "A1", "NewCity_A1_MarketStreet", "Market Street", new Vector2(240, 200), "Home district"),
            new Entry(CityAreaId.A2_StadiumQuarter, "A2", "NewCity_A2_StadiumQuarter", "Stadium Quarter", new Vector2(260, 240), "Riverside Stadium"),
            new Entry(CityAreaId.A3_CivicSquare, "A3", "NewCity_A3_CivicSquare", "Civic Square", new Vector2(200, 180), "Police station"),
            new Entry(CityAreaId.A4_RailwayStationYard, "A4", "NewCity_A4_RailwayStationYard", "Railway Station Yard", new Vector2(240, 160), "Away arrival"),
            new Entry(CityAreaId.A5_Seafront, "A5", "NewCity_A5_Seafront", "Seafront", new Vector2(300, 140), "Beach and promenade"),
            new Entry(CityAreaId.A6_NorthEnd, "A6", "NewCity_A6_NorthEnd", "North End", new Vector2(220, 200), "Rival firm"),
            new Entry(CityAreaId.A7_EastDocks, "A7", "NewCity_A7_EastDocks", "East Docks", new Vector2(260, 200), "Rival firm"),
            new Entry(CityAreaId.A8_OldTown, "A8", "NewCity_A8_OldTown", "Old Town", new Vector2(200, 180), "Rival firm"),
        };

        public static IReadOnlyList<Entry> All => entries;

        public static Entry Get(CityAreaId id)
        {
            foreach (var e in entries) if (e.Id == id) return e;
            throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown city area");
        }

        public static bool TryParse(string codeOrName, out CityAreaId id)
        {
            id = CityAreaId.None;
            if (string.IsNullOrEmpty(codeOrName)) return false;
            foreach (var e in entries)
                if (string.Equals(e.Code, codeOrName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.Scene, codeOrName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.Id.ToString(), codeOrName, StringComparison.OrdinalIgnoreCase))
                { id = e.Id; return true; }
            return false;
        }

        /// <summary>True for a companion (visual) scene name, e.g. NewCity_A1_MarketStreet_Visual.</summary>
        public static bool IsCompanion(string sceneName)
        {
            foreach (var e in entries) if (e.VisualScene == sceneName) return true;
            return false;
        }

        /// <summary>Starts loading the companion scene of an area (additive) or returns null when the area is not split / not loadable.</summary>
        public static UnityEngine.AsyncOperation LoadVisual(Entry e)
        {
            if (UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(e.VisualPath) >= 0)
                return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(e.VisualPath, UnityEngine.SceneManagement.LoadSceneMode.Additive);
#if UNITY_EDITOR
            if (System.IO.File.Exists(e.VisualPath))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(e.VisualPath, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
#endif
            return null;
        }

        /// <summary>True for any scene name that belongs to an area (used to prove one area at a time).</summary>
        public static bool IsAreaScene(string sceneName)
        {
            foreach (var e in entries) if (e.Scene == sceneName) return true;
            return false;
        }
    }
}

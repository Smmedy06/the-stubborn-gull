using System;
using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Singleton holding run progress only: gold, reputation, chart pieces, which harbors are open,
    /// and where the player last docked. It survives scene loads. Gameplay flow lives in GameFlow.
    /// Observer: the HUD listens to its events.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public int Gold { get; private set; }
        public int Fear { get; private set; }
        public int Respect { get; private set; }
        public int ShipsSunk { get; private set; }
        public float PlayTime { get; set; }
        public string LastHarborId { get; set; } = GameConfig.HomeHarborId;
        public int ChartPieces => pieces.Count;

        public event Action<int> GoldChanged;
        public event Action<int, int> ReputationChanged; // (fear, respect)
        public event Action<int> ChartChanged;

        readonly HashSet<string> pieces = new HashSet<string>();
        readonly HashSet<string> openHarbors = new HashSet<string>();
        readonly HashSet<string> mercyHarbors = new HashSet<string>();
        readonly HashSet<string> visited = new HashSet<string>();

        public static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("[GameManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<GameManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            NewGame();
        }

        public void NewGame()
        {
            Gold = GameConfig.StartGold;
            Fear = Respect = ShipsSunk = 0;
            PlayTime = 0f;
            LastHarborId = GameConfig.HomeHarborId;
            pieces.Clear();
            openHarbors.Clear();
            mercyHarbors.Clear();
            visited.Clear();
            GoldChanged?.Invoke(Gold);
            ReputationChanged?.Invoke(Fear, Respect);
            ChartChanged?.Invoke(0);
        }

        // ---- Gold ----
        public void AddGold(int amount)
        {
            Gold = Mathf.Max(0, Gold + amount);
            GoldChanged?.Invoke(Gold);
        }

        public bool SpendGold(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        public void LoseHalfGold()
        {
            Gold /= 2;
            GoldChanged?.Invoke(Gold);
        }

        // ---- Reputation ----
        public void AddFear() { Fear++; ReputationChanged?.Invoke(Fear, Respect); }
        public void AddRespect() { Respect++; ReputationChanged?.Invoke(Fear, Respect); }
        /// <summary>Respect wins ties: Kesh started out to free the sea.</summary>
        public bool IsRespected => Respect >= Fear;

        // ---- Chart & harbors ----
        public bool HasPiece(string harborId) => pieces.Contains(harborId);
        public void CollectPiece(string harborId)
        {
            if (pieces.Add(harborId)) ChartChanged?.Invoke(pieces.Count);
        }

        public bool IsHarborOpen(string harborId) => openHarbors.Contains(harborId);
        public void OpenHarbor(string harborId, bool mercy)
        {
            openHarbors.Add(harborId);
            if (mercy) mercyHarbors.Add(harborId);
        }
        public bool WasMercy(string harborId) => mercyHarbors.Contains(harborId);

        public bool FirstVisit(string harborId) => visited.Add(harborId);

        public void CountSunk() => ShipsSunk++;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("게임 상태")]
        [SerializeField] private int startingGold = 500;
        [SerializeField] private float phaseDurationSeconds = 12f;

        public int Day { get; private set; } = 1;
        public int Gold { get; private set; }
        public DayPhase CurrentPhase { get; private set; } = DayPhase.Morning;

        public List<DayRecord> GrowthHistory { get; private set; } = new();
        private int _todayIncome;
        private int _todayExpense;
        private float _phaseElapsed;

        public event Action<DayPhase> OnPhaseChanged;
        public event Action<int> OnDayChanged;
        public event Action<int> OnGoldChanged;
        public event Action<string> OnLog;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Gold = startingGold;
        }

        void Start()
        {
            var restaurant = RestaurantManager.Instance;
            if (restaurant != null)
            {
                restaurant.OnIncomeEarned += amount =>
                {
                    Gold += amount;
                    _todayIncome += amount;
                    OnGoldChanged?.Invoke(Gold);
                };
            }
        }

        void Update()
        {
            if (phaseDurationSeconds <= 0f) return;
            _phaseElapsed += Time.deltaTime;
            if (_phaseElapsed < phaseDurationSeconds) return;
            _phaseElapsed = 0f;
            AdvancePhase();
        }

        public bool SpendGold(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            _todayExpense += amount;
            OnGoldChanged?.Invoke(Gold);
            return true;
        }

        public void AddGold(int amount)
        {
            Gold += amount;
            _todayIncome += amount;
            OnGoldChanged?.Invoke(Gold);
        }

        public void AdvancePhase()
        {
            _phaseElapsed = 0f;
            switch (CurrentPhase)
            {
                case DayPhase.Morning:
                    CurrentPhase = DayPhase.Wave1;
                    break;
                case DayPhase.Wave1:
                    CurrentPhase = DayPhase.Wave2;
                    break;
                case DayPhase.Wave2:
                    CurrentPhase = DayPhase.Wave3;
                    break;
                case DayPhase.Wave3:
                    CurrentPhase = DayPhase.Evening;
                    break;
                case DayPhase.Evening:
                    CurrentPhase = DayPhase.Night;
                    break;
                case DayPhase.Night:
                    EndDay();
                    return;
            }

            ProcessCurrentPhase();
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        public void AutoDay()
        {
            while (CurrentPhase != DayPhase.Night)
            {
                AdvancePhase();
            }
            AdvancePhase();
        }

        private void ProcessCurrentPhase()
        {
            switch (CurrentPhase)
            {
                case DayPhase.Wave1:
                    RestaurantManager.Instance?.ProcessCustomerWave(1);
                    break;
                case DayPhase.Wave2:
                    RestaurantManager.Instance?.ProcessCustomerWave(2);
                    break;
                case DayPhase.Wave3:
                    RestaurantManager.Instance?.ProcessCustomerWave(3);
                    break;
                case DayPhase.Evening:
                    ProcessEvening();
                    break;
                case DayPhase.Night:
                    ProcessNight();
                    break;
            }
        }

        private void ProcessEvening()
        {
            EmployeeManager.Instance?.ProcessEndOfDay();
            OnLog?.Invoke("저녁 — 직원 휴식, 스트레스 감소");
        }

        private void ProcessNight()
        {
            MergeManager.Instance?.TickMachines();
            OnLog?.Invoke("밤 — 기계 가동, 하루 마무리");
        }

        private void EndDay()
        {
            int net = _todayIncome - _todayExpense;
            GrowthHistory.Add(new DayRecord
            {
                day = Day,
                income = _todayIncome,
                expense = _todayExpense,
                net = net,
                totalGold = Gold
            });

            Day++;
            CurrentPhase = DayPhase.Morning;
            _todayIncome = 0;
            _todayExpense = 0;

            RestaurantManager.Instance?.ResetDaily();

            OnDayChanged?.Invoke(Day);
            OnPhaseChanged?.Invoke(CurrentPhase);
            OnLog?.Invoke($"=== {Day}일차 시작 ===");
        }

        public string GetPhaseDisplayName()
        {
            return CurrentPhase switch
            {
                DayPhase.Morning => "아침",
                DayPhase.Wave1 => "영업 1차",
                DayPhase.Wave2 => "영업 2차",
                DayPhase.Wave3 => "영업 3차",
                DayPhase.Evening => "저녁",
                DayPhase.Night => "밤",
                _ => ""
            };
        }
    }

    [Serializable]
    public struct DayRecord
    {
        public int day;
        public int income;
        public int expense;
        public int net;
        public int totalGold;
    }
}

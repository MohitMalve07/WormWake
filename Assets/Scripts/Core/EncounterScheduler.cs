using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    [Serializable]
    public struct EncounterEvent
    {
        public EncounterType Type;
        public int TriggerDistanceMeters;
        public RegionId Region;
        public BossType Boss;
    }

    /// <summary>
    /// Runs distance milestones (oases, kite oases, region transitions, and bosses) as one
    /// ordered queue. Only one event runs at a time, and the next waits for the configured gap
    /// after the previous one ends. Overdue events are postponed, never skipped, repeated, or stacked.
    /// </summary>
    public class EncounterScheduler
    {
        private readonly List<EncounterEvent> _events = new List<EncounterEvent>(24);
        private int _next;
        private int _earliestDistance;
        private int _minGapMeters;

        public bool IsRunning { get; private set; }
        public bool HasNext => _next < _events.Count;
        public int RemainingCount => Mathf.Max(0, _events.Count - _next);
        public EncounterEvent Next => _events[_next];
        public int NextDueDistance => Mathf.Max(_events[_next].TriggerDistanceMeters, _earliestDistance);

        /// <summary>Where the next boss waits, whatever comes before it.</summary>
        public int NextBossDistance
        {
            get
            {
                for (int i = _next; i < _events.Count; i++)
                    if (_events[i].Type == EncounterType.Boss) return Mathf.Max(_events[i].TriggerDistanceMeters, _earliestDistance);
                return int.MaxValue;
            }
        }

        public void Reset(IEnumerable<EncounterEvent> events, int minGapMeters = 0)
        {
            _events.Clear();
            _next = 0;
            _earliestDistance = 0;
            _minGapMeters = Mathf.Max(0, minGapMeters);
            IsRunning = false;

            if (events == null) return;
            foreach (var ev in events)
            {
                _events.Add(ev);
            }

            _events.Sort(CompareEvents);
        }

        public void ResetFromDefaultSchedule(GameTuningConfig tuning, int startMeters = 0)
        {
            if (tuning == null)
            {
                Reset(null, 0);
                return;
            }

            var list = new List<EncounterEvent>(16);
            AppendLoopEvents(list, startMeters, tuning, includeReturnToGoldsand: false);
            Reset(list, tuning.minEncounterGapMeters);
        }

        public void ScheduleNextLoop(int baseDistanceMeters, GameTuningConfig tuning)
        {
            End(baseDistanceMeters);
            if (tuning == null) return;

            int newStartIndex = _events.Count;
            var loopEvents = new List<EncounterEvent>(16);
            AppendLoopEvents(loopEvents, baseDistanceMeters, tuning, includeReturnToGoldsand: true);
            loopEvents.Sort(CompareEvents);

            _events.AddRange(loopEvents);
            if (_next >= newStartIndex)
            {
                _next = newStartIndex;
            }
        }

        private static void AppendLoopEvents(List<EncounterEvent> list, int baseDistanceMeters, GameTuningConfig tuning, bool includeReturnToGoldsand)
        {
            int oasisStep = Mathf.Max(100, tuning.oasisIntervalMeters);
            int maxScheduledDistance = Mathf.Max(oasisStep, tuning.mabelBossDistance);

            if (includeReturnToGoldsand)
            {
                list.Add(new EncounterEvent
                {
                    Type = EncounterType.RegionTransition,
                    TriggerDistanceMeters = baseDistanceMeters + Mathf.Max(200, tuning.minEncounterGapMeters),
                    Region = RegionId.GoldsandSea
                });
            }

            int oasisIndex = 0;
            for (int d = oasisStep; d <= maxScheduledDistance; d += oasisStep)
            {
                oasisIndex++;
                bool hasKites = (oasisIndex % 2) == 1;
                list.Add(new EncounterEvent
                {
                    Type = hasKites ? EncounterType.KiteOasis : EncounterType.Oasis,
                    TriggerDistanceMeters = baseDistanceMeters + d
                });
            }

            list.Add(new EncounterEvent
            {
                Type = EncounterType.RegionTransition,
                TriggerDistanceMeters = baseDistanceMeters + tuning.saltMirrorDistance,
                Region = RegionId.SaltMirror
            });
            list.Add(new EncounterEvent
            {
                Type = EncounterType.RegionTransition,
                TriggerDistanceMeters = baseDistanceMeters + tuning.sunkenCityDistance,
                Region = RegionId.SunkenCity
            });
            list.Add(new EncounterEvent
            {
                Type = EncounterType.RegionTransition,
                TriggerDistanceMeters = baseDistanceMeters + tuning.blackGlassDistance,
                Region = RegionId.BlackGlass
            });

            list.Add(new EncounterEvent
            {
                Type = EncounterType.Boss,
                TriggerDistanceMeters = baseDistanceMeters + tuning.tollCrabDistance,
                Boss = BossType.TollCrab
            });
            list.Add(new EncounterEvent
            {
                Type = EncounterType.Boss,
                TriggerDistanceMeters = baseDistanceMeters + tuning.kiteBaronDistance,
                Boss = BossType.KiteBaron
            });
            list.Add(new EncounterEvent
            {
                Type = EncounterType.Boss,
                TriggerDistanceMeters = baseDistanceMeters + tuning.mabelBossDistance,
                Boss = BossType.Mabel
            });
        }

        public bool IsDue(int currentDistanceMeters)
        {
            return !IsRunning && HasNext && currentDistanceMeters >= NextDueDistance;
        }

        public EncounterEvent Begin()
        {
            if (IsRunning || !HasNext)
            {
                throw new InvalidOperationException("Cannot begin encounter when none is ready or one is already running.");
            }
            IsRunning = true;
            return _events[_next++];
        }

        public void End(int currentDistanceMeters)
        {
            IsRunning = false;
            _earliestDistance = currentDistanceMeters + _minGapMeters;
        }

        private static int CompareEvents(EncounterEvent a, EncounterEvent b)
        {
            int distCmp = a.TriggerDistanceMeters.CompareTo(b.TriggerDistanceMeters);
            if (distCmp != 0) return distCmp;
            return GetTypePriority(a.Type).CompareTo(GetTypePriority(b.Type));
        }

        private static int GetTypePriority(EncounterType type)
        {
            switch (type)
            {
                case EncounterType.RegionTransition: return 0;
                case EncounterType.Oasis: return 1;
                case EncounterType.KiteOasis: return 2;
                case EncounterType.Boss: return 3;
                default: return 4;
            }
        }
    }
}

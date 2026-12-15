using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace vmPing.Probes
{
    public class PingStatistics : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private uint _sent;
        public uint Sent
        {
            get => _sent;
            set { _sent = value; OnPropertyChanged(); OnPropertyChanged(nameof(LossText)); }
        }

        private uint _received;
        public uint Received
        {
            get => _received;
            set { _received = value; OnPropertyChanged(); }
        }

        private uint _lost;
        public uint Lost
        {
            get => _lost;
            set
            {
                // A higher count means the last ping was lost.
                if (value > _lost)
                {
                    _isLastLost = true;
                    AddHistory(null);
                }
                _lost = value;
                OnPropertyChanged();
                OnLatencyChanged();
            }
        }

        // Round-trip times of the replies received, in milliseconds.
        public long MinimumTime { get; private set; }
        public long MaximumTime { get; private set; }
        public double AverageTime => _timeCount == 0 ? 0 : (double)_totalTime / _timeCount;

        private long _totalTime;
        private long _timeCount;

        public void AddRoundTripTime(long milliseconds)
        {
            if (_timeCount == 0 || milliseconds < MinimumTime)
            {
                MinimumTime = milliseconds;
            }
            if (milliseconds > MaximumTime)
            {
                MaximumTime = milliseconds;
            }

            _totalTime += milliseconds;
            _timeCount++;
            LastTime = milliseconds;
            _isLastLost = false;
            AddHistory(milliseconds);
            OnLatencyChanged();
        }

        // The last few round-trip times for the card's graph, oldest first. A lost ping is null.
        public const int HistoryLength = 30;
        private readonly Queue<long?> _history = new Queue<long?>();
        private readonly object _historyLock = new object();

        // Goes up each time the history changes, so the graph knows to redraw.
        public int HistoryVersion { get; private set; }

        public long?[] GetHistory()
        {
            lock (_historyLock)
            {
                return _history.ToArray();
            }
        }

        private void AddHistory(long? milliseconds)
        {
            lock (_historyLock)
            {
                _history.Enqueue(milliseconds);
                while (_history.Count > HistoryLength)
                {
                    _history.Dequeue();
                }
                HistoryVersion++;
            }
            OnPropertyChanged(nameof(HistoryVersion));
        }

        // The round-trip time of the last reply, in milliseconds.
        public long LastTime { get; private set; }
        private bool _isLastLost;

        // Texts for the probe card: the big latency number and its unit, and the lines beside it.
        public string LatencyText =>
            _isLastLost ? "Timeout"
            : _timeCount == 0 ? "\u2013"
            : LastTime < 1 ? "<1"
            : LastTime.ToString();

        public string LatencyUnit => _isLastLost || _timeCount == 0 ? string.Empty : "ms";

        public string LossText => _sent == 0 ? string.Empty : $"Loss {(_lost * 100) / _sent} %";

        public string AverageText => _timeCount == 0 ? string.Empty : $"Avg {System.Math.Round(AverageTime)} ms";

        private void OnLatencyChanged()
        {
            OnPropertyChanged(nameof(LatencyText));
            OnPropertyChanged(nameof(LatencyUnit));
            OnPropertyChanged(nameof(LossText));
            OnPropertyChanged(nameof(AverageText));
        }

        public void Reset()
        {
            _sent = _received = _lost = 0;
            MinimumTime = MaximumTime = 0;
            _totalTime = _timeCount = 0;
            LastTime = 0;
            _isLastLost = false;
            lock (_historyLock)
            {
                _history.Clear();
                HistoryVersion++;
            }
            OnPropertyChanged(nameof(HistoryVersion));
            OnPropertyChanged(nameof(Sent));
            OnPropertyChanged(nameof(Received));
            OnPropertyChanged(nameof(Lost));
            OnLatencyChanged();
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}

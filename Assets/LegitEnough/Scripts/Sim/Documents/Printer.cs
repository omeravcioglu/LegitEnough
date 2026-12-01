using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>The desk printer. Pages print one at a time in real time and land in the tray.</summary>
    public sealed partial class Printer
    {
        readonly List<PrintedPage> _queue = new List<PrintedPage>();
        float _jamAt = 2f;

        public EquipmentDef Model;
        /// <summary>1 = healthy; a broken printer runs slower until repaired.</summary>
        public float Slowdown = 1f;
        /// <summary>False during a power cut.</summary>
        public bool Powered = true;
        public PrintedPage Printing { get; private set; }
        /// <summary>0..1 progress of the page currently printing.</summary>
        public float Progress { get; private set; }
        public bool Jammed { get; private set; }
        /// <summary>Tutorial: the next page jams at 40% on purpose.</summary>
        public bool ForceJamNextPage;
        /// <summary>The current jam is the tutorial one: clearing it never smudges.</summary>
        public bool SafeJam { get; private set; }
        public readonly List<PrintedPage> Tray = new List<PrintedPage>();

        public Printer(EquipmentDef model)
        {
            Model = model;
        }

        public int Queued => _queue.Count;
        public bool Busy => Printing != null || _queue.Count > 0;

        public void Enqueue(PrintedPage page) => _queue.Add(page);

        /// <summary>Returns a page that just finished printing this tick, if any.</summary>
        public PrintedPage Tick(float dt, Rng rng)
        {
            if (Jammed || !Powered || dt <= 0f) return null;
            if (Printing == null)
            {
                if (_queue.Count == 0) return null;
                Printing = _queue[0];
                _queue.RemoveAt(0);
                Progress = 0f;
                if (ForceJamNextPage)
                {
                    ForceJamNextPage = false;
                    _jamAt = 0.4f;
                    SafeJam = true;
                }
                else
                {
                    _jamAt = rng.Chance(Model.JamChance) ? rng.Range(0.25f, 0.8f) : 2f;
                    SafeJam = false;
                }
            }

            float seconds = Model.PrintSeconds * Math.Max(1f, Slowdown);
            // A visa sticker is a small print.
            if (Printing.Data != null && Printing.Data.DocType == DocType.Visa) seconds *= Balance.VisaPrintTimeFactor;
            Progress += dt / seconds;
            if (Progress >= _jamAt)
            {
                Progress = _jamAt;
                _jamAt = 2f;
                Jammed = true;
                return null;
            }
            if (Progress < 1f) return null;

            var done = Printing;
            Tray.Add(done);
            Printing = null;
            Progress = 0f;
            return done;
        }

        /// <summary>Yank the paper out and slap the side panel. Half the time the page survives cleanly.</summary>
        public void ClearJam(Rng rng)
        {
            if (!Jammed) return;
            Jammed = false;
            if (SafeJam)
            {
                SafeJam = false;
                return;
            }
            if (Printing != null && rng.Chance(0.5f)) Printing.Smudged = true;
        }

        /// <summary>Everything in and on the printer goes (a raid): the queue, the page in progress, the tray, any jam.</summary>
        public void ClearAll()
        {
            _queue.Clear();
            Tray.Clear();
            Printing = null;
            Progress = 0f;
            Jammed = false;
            SafeJam = false;
            _jamAt = 2f;
        }

        public PrintedPage TakeFromTray(int pageId)
        {
            int i = Tray.FindIndex(p => p.Id == pageId);
            if (i < 0) return null;
            var p = Tray[i];
            Tray.RemoveAt(i);
            return p;
        }
    }
}

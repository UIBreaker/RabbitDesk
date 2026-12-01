using System;

namespace RabbitDesk
{
    internal sealed class FramePacer
    {
        private static readonly int[] Rates = { 15, 20, 30, 45, 60 };
        private readonly int maximumBitrate;
        private readonly Func<int, bool> setBitrate;
        private int level = 2;
        private int workPressure, sendPressure, healthy;
        private bool bitrateControl = true;

        internal int Fps { get { return Rates[level]; } }
        internal int Bitrate { get; private set; }

        internal FramePacer(int maximumBitrate, Func<int, bool> setBitrate)
        {
            this.maximumBitrate = maximumBitrate;
            this.setBitrate = setBitrate;
            Bitrate = maximumBitrate;
        }

        internal void Observe(int pipelineUs, int sendUs)
        {
            int budget = 1000000 / Fps;
            bool sendingSlow = sendUs > Math.Min(12000, budget / 3);
            sendPressure = sendingSlow ? sendPressure + 1 : Math.Max(0, sendPressure - 1);
            workPressure = pipelineUs > budget || sendingSlow ? workPressure + 1 : Math.Max(0, workPressure - 1);
            if (sendPressure >= 4)
            {
                ChangeBitrate(Math.Max(700000, Bitrate * 3 / 4));
                sendPressure = 0;
            }
            if (workPressure >= 4)
            {
                level = Math.Max(0, level - 1);
                workPressure = healthy = 0;
            }
            if (pipelineUs < budget * 2 / 3 && sendUs < 5000)
            {
                if (++healthy < 120) return;
                level = Math.Min(Rates.Length - 1, level + 1);
                ChangeBitrate(Math.Min(maximumBitrate, Bitrate * 5 / 4));
                healthy = 0;
            }
            else healthy = 0;
        }

        private void ChangeBitrate(int next)
        {
            if (!bitrateControl || next == Bitrate) return;
            bitrateControl = setBitrate(next);
            if (bitrateControl) Bitrate = next;
        }
    }
}

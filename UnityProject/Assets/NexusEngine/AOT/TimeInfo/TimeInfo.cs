using UnityTime = UnityEngine.Time;

namespace NexusEngine
{
    public static class TimeInfo
    {
        public static double Time { get; private set; }

        public static double UnscaledTime { get; private set; }

        public static float DeltaTime { get; private set; }

        public static float UnscaledDeltaTime { get; private set; }

        public static float FixedDeltaTime { get; private set; }

        public static float FixedUnscaledDeltaTime { get; private set; }

        public static int FrameCount { get; private set; }

        internal static void SampleFrame()
        {
            Time = UnityTime.timeAsDouble;
            UnscaledTime = UnityTime.unscaledTimeAsDouble;
            DeltaTime = UnityTime.deltaTime;
            UnscaledDeltaTime = UnityTime.unscaledDeltaTime;
            FrameCount = UnityTime.frameCount;
        }

        internal static void SampleFixed()
        {
            FixedDeltaTime = UnityTime.fixedDeltaTime;
            FixedUnscaledDeltaTime = UnityTime.fixedUnscaledDeltaTime;
            FrameCount = UnityTime.frameCount;
        }
    }
}
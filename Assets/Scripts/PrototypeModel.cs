using System;

namespace WallDance
{
    [Serializable]
    public sealed class PrototypeSettings
    {
        public const double Width = 1920;
        public const double Height = 1080;
        public const double PixelsPerUnit = 100;
        public const double Duration = 60;
        public const double HorizontalSpeed = 240;
        public const double StartX = 96;
        public double verticalSpeed = 150;
        public double turnResponse = 0.32;
        public double previewSeconds = 2.4;
        public const double HeadRadius = 10;
        public double Margin => 140;
        public double EndX => StartX + HorizontalSpeed * Duration;
        public double MapWidth => EndX + Width * 0.5;

        public void Validate()
        {
            RequireFinitePositive(verticalSpeed, nameof(verticalSpeed));
            RequireFinitePositive(turnResponse, nameof(turnResponse));
            RequireFinitePositive(previewSeconds, nameof(previewSeconds));
        }

        private static void RequireFinitePositive(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
                throw new ArgumentOutOfRangeException(name, "Must be finite and positive.");
        }
    }

    // No Unity dependency: the runtime and automated checks share this model.
    public sealed class RibbonMotion
    {
        private readonly PrototypeSettings settings;
        public double Time { get; private set; }
        public double X => PrototypeSettings.StartX + Time * PrototypeSettings.HorizontalSpeed;
        public double Y { get; private set; }
        public double VerticalVelocity { get; private set; }

        public RibbonMotion(PrototypeSettings settings, double startY)
        {
            settings.Validate();
            this.settings = settings;
            Y = startY;
        }

        public void AdvanceTo(double time, bool held)
        {
            if (double.IsNaN(time) || double.IsInfinity(time) || time < Time)
                throw new ArgumentOutOfRangeException(nameof(time));
            time = Math.Min(time, PrototypeSettings.Duration);
            double dt = time - Time;
            double target = held ? settings.verticalSpeed : -settings.verticalSpeed;
            double decay = Math.Exp(-dt / settings.turnResponse);
            // Exact integration of a first-order velocity response, independent of FPS.
            Y += target * dt + (VerticalVelocity - target) * settings.turnResponse * (1 - decay);
            VerticalVelocity = target + (VerticalVelocity - target) * decay;
            double clamped = Math.Max(settings.Margin, Math.Min(PrototypeSettings.Height - settings.Margin, Y));
            if (clamped != Y) VerticalVelocity = 0;
            Y = clamped;
            Time = time;
        }
    }

    public static class PrototypeTimeline
    {
        public static readonly double[] Sections = { 0, 12, 26.4, 40.8, 60 };

        public static int SectionAt(double time)
        {
            for (int i = 1; i < Sections.Length - 1; i++)
                if (time < Sections[i]) return i - 1;
            return 3;
        }

        public static double SectionEdgeX(int index, PrototypeSettings settings)
        {
            if (index < 0 || index > 4) throw new ArgumentOutOfRangeException(nameof(index));
            if (index == 0) return 0;
            if (index == 4) return settings.MapWidth;
            return PrototypeSettings.StartX + Sections[index] * PrototypeSettings.HorizontalSpeed;
        }

        public static double CameraLeft(double time, PrototypeSettings settings)
        {
            time = Math.Max(0, Math.Min(PrototypeSettings.Duration, time));
            double endBlend = Math.Max(0, Math.Min(1, (time - 55.2) / 4.8));
            endBlend = endBlend * endBlend * (3 - 2 * endBlend);
            double screenFraction = 0.6 - 0.1 * endBlend;
            double x = PrototypeSettings.StartX + time * PrototypeSettings.HorizontalSpeed;
            return Math.Max(0, Math.Min(settings.MapWidth - PrototypeSettings.Width,
                x - PrototypeSettings.Width * screenFraction));
        }

    }

    public sealed class PrototypeRun
    {
        public const int SampleRate = 60;
        private readonly PrototypeSettings settings;
        public RouteProfile Route { get; }
        public RibbonMotion Motion { get; }
        public bool Automatic { get; }
        public CollisionCounter Collisions { get; } = new CollisionCounter();
        private int controlTick = -1;
        private bool automaticHeld;
        private const int SimulationRate = 120;
        public event Action<double, double, double> MotionSampled;

        public PrototypeRun(PrototypeSettings settings, RouteProfile route, bool automatic)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            this.settings = settings;
            Route = route;
            Automatic = automatic;
            Motion = new RibbonMotion(settings, route.CentreAt(PrototypeSettings.StartX));
        }

        public double ReferenceY(double time) => Route.CentreAt(PrototypeSettings.StartX +
            Math.Max(0, Math.Min(PrototypeSettings.Duration, time)) * PrototypeSettings.HorizontalSpeed);

        public void AdvanceTo(double time, bool held)
        {
            if (double.IsNaN(time) || double.IsInfinity(time) || time < Motion.Time)
                throw new ArgumentOutOfRangeException(nameof(time));
            time = Math.Min(time, PrototypeSettings.Duration);
            // Substeps prevent low render FPS from skipping a brief boundary contact.
            while (Motion.Time < time)
            {
                int tick = (int)Math.Floor(Motion.Time * SimulationRate + 1e-7);
                double next = Math.Min(time, (tick + 1.0) / SimulationRate);
                if (Automatic && tick != controlTick)
                {
                    double predicted = Motion.Y + Motion.VerticalVelocity * settings.turnResponse;
                    automaticHeld = ReferenceY(Motion.Time + settings.turnResponse) > predicted;
                    controlTick = tick;
                }
                Motion.AdvanceTo(next, Automatic ? automaticHeld : held);
                Collisions.Observe(Route.Collides(Motion.X, Motion.Y, PrototypeSettings.HeadRadius));
                MotionSampled?.Invoke(Motion.Time, Motion.X, Motion.Y);
            }
        }
    }

    public sealed class PrototypeSession
    {
        public bool Running { get; private set; }
        public bool Started { get; private set; }
        public double Time { get; private set; }
        private double anchor;
        private double elapsedAtAnchor;

        public void Start(double now)
        {
            Time = elapsedAtAnchor = 0;
            anchor = now;
            Running = Started = true;
        }

        public void Tick(double now)
        {
            if (!Running) return;
            Time = Math.Min(PrototypeSettings.Duration, elapsedAtAnchor + Math.Max(0, now - anchor));
            if (Time >= PrototypeSettings.Duration) Running = false;
        }

        public void TogglePause(double now)
        {
            if (!Started || Time >= PrototypeSettings.Duration) return;
            if (Running)
            {
                Tick(now);
                elapsedAtAnchor = Time;
                Running = false;
            }
            else
            {
                anchor = now;
                Running = true;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Numerics;

namespace WallDance
{
    [Serializable]
    public sealed class RibbonVisualSettings
    {
        public float dynamicLength = 0.5f;
        public float transitionLength = 0.8f;
        public float maxTrailLength = 4.8f;
        public float width = 0.6f;
        public float sampleSpacing = 0.04f;
        public float windAmplitude = 0.05f;
        public float windSpeed = 0.7f;
        public float windSpatialScale = 1.6f;
        public float inertiaDelay = 0.15f;
        public float inertiaStrength = 0.2f;
        public float springStiffness = 64;
        public float neighbourElasticity = 24;
        public float damping = 14;
        public float maximumDisplacement = 0.15f;
        public float rollStrength = 0.6f;
        public float minimumWidthRatio = 0.65f;
        public float solidifySpeed = 6;
        public float dynamicOpacity = 1;
        public float staticOpacity = 0.8f;
        public float textureLength = 8;
        public int chunkSegments = 128;
        public int windSeed = 37;

        public void Validate()
        {
            foreach (float value in new[] { dynamicLength, transitionLength, maxTrailLength, width, sampleSpacing, inertiaDelay,
                springStiffness, damping, maximumDisplacement, solidifySpeed, textureLength })
                if (!Finite(value) || value <= 0) throw new ArgumentOutOfRangeException("Ribbon settings", "Lengths, times and physical coefficients must be finite and positive.");
            foreach (float value in new[] { windAmplitude, windSpeed, windSpatialScale, inertiaStrength, neighbourElasticity, rollStrength })
                if (!Finite(value) || value < 0) throw new ArgumentOutOfRangeException("Ribbon settings", "Force parameters must be finite and non-negative.");
            foreach (float value in new[] { minimumWidthRatio, dynamicOpacity, staticOpacity })
                if (!Finite(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException("Ribbon settings", "Ratios and opacity must be in [0, 1].");
            if (chunkSegments < 8 || chunkSegments > 1024) throw new ArgumentOutOfRangeException(nameof(chunkSegments));
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public readonly struct RibbonRow
    {
        public readonly Vector2 Centre;
        public readonly Vector2 Normal;
        public readonly float Width;
        public readonly float Distance;
        public readonly float Solid;

        public RibbonRow(Vector2 centre, Vector2 normal, float width, float distance, float solid)
        {
            Centre = centre;
            Normal = normal;
            Width = width;
            Distance = distance;
            Solid = solid;
        }

        public Vector2 Left => Centre + Normal * (Width * 0.5f);
        public Vector2 Right => Centre - Normal * (Width * 0.5f);
    }

    // Authoritative anchors never move. Only offsets of the unfrozen suffix are simulated.
    public sealed class RibbonVisualModel
    {
        private sealed class Node
        {
            public Vector2 Anchor;
            public float Distance;
            public Vector2 Offset;
            public Vector2 Velocity;
            public float Roll;
            public float RollVelocity;
            public float Solid;
            public RibbonRow FrozenRow;
        }

        private readonly RibbonVisualSettings settings;
        private readonly float spacing;
        private readonly List<Node> nodes = new List<Node>();
        private Vector2[] forces = new Vector2[128];
        private Vector2 head;
        private Vector2 headVelocity;
        private Vector2 filteredVelocity;
        private float distance;
        private double lastRecordTime;
        private double simulationTime;
        private double accumulator;
        private bool complete;
        private const double FixedStep = 1.0 / 120;

        public int Count => nodes.Count;
        public int FrozenCount { get; private set; }
        public int SimulatedNodesLastStep { get; private set; }
        public Vector2 Head => head;
        public float Distance => distance;
        public bool HasLiveHead => !complete && distance - nodes[nodes.Count - 1].Distance > 0.000001f;
        public bool FullyFrozen => complete && FrozenCount == Count;
        public int ActiveCount => Count - FrozenCount + (HasLiveHead ? 1 : 0);

        public RibbonVisualModel(RibbonVisualSettings settings, Vector2 start)
        {
            settings.Validate();
            this.settings = settings;
            spacing = settings.sampleSpacing;
            head = start;
            nodes.Add(new Node { Anchor = start });
        }

        public Vector2 AnchorAt(int index) => nodes[index].Anchor;

        public void Record(Vector2 point, double time)
        {
            if (complete) throw new InvalidOperationException("Cannot add motion to a completed ribbon.");
            if (time < lastRecordTime || double.IsNaN(time) || double.IsInfinity(time) ||
                float.IsNaN(point.X) || float.IsNaN(point.Y) || float.IsInfinity(point.X) || float.IsInfinity(point.Y))
                throw new ArgumentOutOfRangeException(nameof(time));
            Vector2 delta = point - head;
            float length = delta.Length();
            if (time > lastRecordTime) headVelocity = delta / (float)(time - lastRecordTime);
            float endDistance = distance + length;
            float nextDistance = nodes[nodes.Count - 1].Distance + spacing;
            while (length > 0.000001f && nextDistance <= endDistance)
            {
                float blend = (nextDistance - distance) / length;
                nodes.Add(new Node { Anchor = Vector2.Lerp(head, point, blend), Distance = nextDistance });
                nextDistance = nodes[nodes.Count - 1].Distance + spacing;
            }
            head = point;
            distance = endDistance;
            lastRecordTime = time;
        }

        public void Complete()
        {
            if (complete) return;
            if (HasLiveHead) nodes.Add(new Node { Anchor = head, Distance = distance });
            complete = true;
            headVelocity = Vector2.Zero;
        }

        public void Advance(double deltaTime)
        {
            if (deltaTime < 0 || double.IsNaN(deltaTime) || double.IsInfinity(deltaTime))
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            accumulator += deltaTime;
            while (accumulator + 1e-10 >= FixedStep && !FullyFrozen)
            {
                Step((float)FixedStep);
                accumulator -= FixedStep;
            }
            if (FullyFrozen) accumulator = 0;
        }

        private void Step(float dt)
        {
            simulationTime += dt;
            filteredVelocity = Vector2.Lerp(filteredVelocity, headVelocity, 1 - (float)Math.Exp(-dt / settings.inertiaDelay));
            Vector2 inertia = (filteredVelocity - headVelocity) * settings.inertiaDelay * settings.inertiaStrength;
            int active = Count - FrozenCount;
            if (forces.Length < active) Array.Resize(ref forces, Math.Max(active, forces.Length * 2));
            SimulatedNodesLastStep = active;
            int first = FrozenCount;
            for (int i = first; i < Count; i++)
            {
                Node node = nodes[i];
                float behind = distance - node.Distance;
                float progress = Clamp01((behind - settings.dynamicLength) / settings.transitionLength);
                float targetSolid = complete ? 1 : Smooth(progress);
                node.Solid = Math.Max(node.Solid, Math.Min(targetSolid, node.Solid + settings.solidifySpeed * dt));
                float attachment = Smooth(Clamp01(behind / Math.Min(0.3f, settings.dynamicLength * 0.2f)));
                Vector2 normal = NormalAt(i);
                float wind = Noise(node.Distance * settings.windSpatialScale + (float)simulationTime * settings.windSpeed, settings.windSeed);
                wind = 0.7f * wind + 0.3f * Noise(node.Distance * settings.windSpatialScale * 2.7f - (float)simulationTime * settings.windSpeed * 1.8f, settings.windSeed + 91);
                Vector2 target = (normal * (settings.windAmplitude * wind) + inertia) * attachment;
                Vector2 before = i > 0 ? nodes[i - 1].Offset : Vector2.Zero;
                Vector2 after = i + 1 < Count ? nodes[i + 1].Offset : Vector2.Zero;
                forces[i - first] = (target - node.Offset) * settings.springStiffness +
                    (before + after - 2 * node.Offset) * settings.neighbourElasticity;
            }
            float damping = (float)Math.Exp(-settings.damping * dt);
            for (int i = first; i < Count; i++)
            {
                Node node = nodes[i];
                float behind = distance - node.Distance;
                float attachment = Smooth(Clamp01(behind / Math.Min(0.3f, settings.dynamicLength * 0.2f)));
                node.Velocity = (node.Velocity + forces[i - first] * dt) * damping;
                node.Offset += node.Velocity * dt;
                float offsetLength = node.Offset.Length();
                if (offsetLength > settings.maximumDisplacement)
                {
                    node.Offset *= settings.maximumDisplacement / offsetLength;
                    node.Velocity *= 0.5f;
                }
                float torque = Noise(node.Distance * 2.3f + (float)simulationTime * 0.8f, settings.windSeed + 163) * settings.rollStrength;
                torque += Vector2.Dot(inertia, NormalAt(i)) * 3;
                node.RollVelocity = (node.RollVelocity + (torque - node.Roll) * settings.springStiffness * 0.5f * dt) * damping;
                node.Roll += node.RollVelocity * dt;
                if (attachment == 0) node.Offset = node.Velocity = Vector2.Zero;
                if (node.Solid >= 1)
                {
                    node.Offset = node.Velocity = Vector2.Zero;
                    node.FrozenRow = new RibbonRow(node.Anchor, NormalAt(i), settings.width, node.Distance, 1);
                }
            }
            while (FrozenCount < Count && nodes[FrozenCount].Solid >= 1) FrozenCount++;
        }

        public RibbonRow RowAt(int index)
        {
            if (index == Count && HasLiveHead)
                return new RibbonRow(head, HeadNormal(), settings.width, distance, 0);
            Node node = nodes[index];
            if (index < FrozenCount) return node.FrozenRow;
            float behind = distance - node.Distance;
            float attachment = Smooth(Clamp01(behind / Math.Min(0.3f, settings.dynamicLength * 0.2f)));
            float rollWidth = settings.minimumWidthRatio + (1 - settings.minimumWidthRatio) * Math.Abs((float)Math.Cos(node.Roll));
            float width = settings.width * (1 - (1 - rollWidth) * attachment * (1 - node.Solid));
            return new RibbonRow(node.Anchor + node.Offset * (attachment * (1 - node.Solid)), NormalAt(index), width, node.Distance, node.Solid);
        }

        private Vector2 NormalAt(int index)
        {
            Vector2 before = nodes[Math.Max(0, index - 1)].Anchor;
            Vector2 after = index + 1 < Count ? nodes[index + 1].Anchor : head;
            Vector2 direction = after - before;
            if (direction.LengthSquared() < 0.0000001f) return HeadNormal();
            direction = Vector2.Normalize(direction);
            return new Vector2(-direction.Y, direction.X);
        }

        private Vector2 HeadNormal()
        {
            Vector2 direction = headVelocity.LengthSquared() > 0.0000001f ? Vector2.Normalize(headVelocity) : Vector2.UnitX;
            return new Vector2(-direction.Y, direction.X);
        }

        private static float Clamp01(float value) => Math.Max(0, Math.Min(1, value));
        private static float Smooth(float value) => value * value * (3 - 2 * value);

        private static float Noise(float value, int seed)
        {
            int cell = (int)Math.Floor(value);
            float t = Smooth(value - cell);
            float a = Hash(cell, seed);
            return a + (Hash(cell + 1, seed) - a) * t;
        }

        private static float Hash(int cell, int seed)
        {
            unchecked
            {
                uint hash = (uint)(cell * 374761393 + seed * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177;
                hash ^= hash >> 16;
                return (hash & 0xffffff) / 8388607.5f - 1;
            }
        }
    }
}

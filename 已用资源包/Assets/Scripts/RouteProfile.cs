using System;
using System.Collections.Generic;
using System.Globalization;

namespace WallDance
{
    public sealed class RouteProfile
    {
        public double[] X { get; }
        public double[] Lower { get; }
        public double[] Upper { get; }
        public int Count => X.Length;

        public RouteProfile(double[] x, double[] lower, double[] upper)
        {
            if (x == null || lower == null || upper == null || x.Length < 2 ||
                x.Length != lower.Length || x.Length != upper.Length)
                throw new ArgumentException("Route needs matching x, lower and upper arrays.");
            for (int i = 0; i < x.Length; i++)
            {
                if (!Finite(x[i]) || !Finite(lower[i]) || !Finite(upper[i]) || lower[i] >= upper[i] ||
                    (i > 0 && x[i] <= x[i - 1]))
                    throw new ArgumentException("Route coordinates must be finite, ordered and have positive width.");
            }
            X = (double[])x.Clone();
            Lower = (double[])lower.Clone();
            Upper = (double[])upper.Clone();
        }

        public static RouteProfile Parse(string csv)
        {
            var x = new List<double>();
            var lower = new List<double>();
            var upper = new List<double>();
            string[] lines = csv.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 3 || lines[0].Trim() != "x,lower,upper")
                throw new FormatException("Invalid route CSV header.");
            for (int i = 1; i < lines.Length; i++)
            {
                string[] fields = lines[i].Split(',');
                if (fields.Length != 3) throw new FormatException("Invalid route row " + i);
                x.Add(double.Parse(fields[0], CultureInfo.InvariantCulture));
                lower.Add(double.Parse(fields[1], CultureInfo.InvariantCulture));
                upper.Add(double.Parse(fields[2], CultureInfo.InvariantCulture));
            }
            return new RouteProfile(x.ToArray(), lower.ToArray(), upper.ToArray());
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        private int Span(double x)
        {
            int index = Array.BinarySearch(X, x);
            if (index < 0) index = ~index - 1;
            return Math.Max(0, Math.Min(X.Length - 2, index));
        }

        private double Sample(double[] values, double x)
        {
            int i = Span(x);
            double blend = Math.Max(0, Math.Min(1, (x - X[i]) / (X[i + 1] - X[i])));
            return values[i] + (values[i + 1] - values[i]) * blend;
        }

        public double LowerAt(double x) => Sample(Lower, x);
        public double UpperAt(double x) => Sample(Upper, x);
        public double CentreAt(double x) => (LowerAt(x) + UpperAt(x)) * 0.5;

        public bool Collides(double x, double y, double radius)
        {
            if (x < X[0] || x > X[X.Length - 1] || y <= LowerAt(x) || y >= UpperAt(x)) return true;
            int first = Span(x - radius);
            int last = Span(x + radius);
            for (int i = first; i <= last; i++)
            {
                if (DistanceSquared(x, y, X[i], Lower[i], X[i + 1], Lower[i + 1]) <= radius * radius ||
                    DistanceSquared(x, y, X[i], Upper[i], X[i + 1], Upper[i + 1]) <= radius * radius)
                    return true;
            }
            return false;
        }

        private static double DistanceSquared(double x, double y, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax;
            double dy = by - ay;
            double t = Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)));
            double ex = x - (ax + t * dx);
            double ey = y - (ay + t * dy);
            return ex * ex + ey * ey;
        }
    }

    public sealed class CollisionCounter
    {
        public int Count { get; private set; }
        public bool Touching { get; private set; }

        public void Observe(bool touching)
        {
            if (touching && !Touching) Count++;
            Touching = touching;
        }
    }
}

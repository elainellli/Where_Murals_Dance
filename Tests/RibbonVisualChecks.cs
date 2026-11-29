using System;
using System.Numerics;
using WallDance;

internal static class RibbonVisualChecks
{
    private static int assertions;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }

    public static int Run(RouteProfile route)
    {
        var settings = new RibbonVisualSettings();
        var game = new PrototypeRun(new PrototypeSettings(), route, true);
        var baseline = new PrototypeRun(new PrototypeSettings(), route, true);
        var visual = new RibbonVisualModel(settings, new Vector2(0.96f, (float)(game.Motion.Y / 100)));
        game.MotionSampled += (time, x, y) => visual.Record(new Vector2((float)(x / 100), (float)(y / 100)), time);
        Vector2 frozenLeft = default;
        Vector2 frozenRight = default;
        bool snapshot = false;
        bool movedVisually = false;
        bool widthChanged = false;
        int maxActive = 0;
        for (int frame = 1; frame <= 1200; frame++)
        {
            double time = frame / 60.0;
            game.AdvanceTo(time, false);
            baseline.AdvanceTo(time, false);
            visual.Advance(1.0 / 60);
            Require(game.Motion.X == baseline.Motion.X && game.Motion.Y == baseline.Motion.Y &&
                game.Collisions.Count == baseline.Collisions.Count, "Visual physics cannot change gameplay state");
            Require(visual.Head == new Vector2((float)(game.Motion.X / 100), (float)(game.Motion.Y / 100)),
                "Visual head follows authoritative position exactly");
            RibbonRow head = visual.RowAt(visual.HasLiveHead ? visual.Count : visual.Count - 1);
            Require(Vector2.Distance(head.Centre, visual.Head) < 1e-6, "Mesh head stays pinned to real head");
            maxActive = Math.Max(maxActive, visual.ActiveCount);
            for (int i = visual.FrozenCount; i < visual.Count; i++)
            {
                RibbonRow row = visual.RowAt(i);
                Require(!float.IsNaN(row.Centre.X) && !float.IsNaN(row.Centre.Y), "Spring simulation remains finite");
                Require(row.Width >= settings.width * settings.minimumWidthRatio - 1e-6 && row.Width <= settings.width + 1e-6,
                    "Local flip width stays between 40 and 100 percent");
                Require(row.Solid >= 0 && row.Solid <= 1, "Solidification is continuous and bounded");
                movedVisually |= Vector2.Distance(row.Centre, visual.AnchorAt(i)) > 0.001;
                widthChanged |= row.Width < settings.width * 0.99;
            }
            if (!snapshot && visual.FrozenCount > 100)
            {
                frozenLeft = visual.RowAt(50).Left;
                frozenRight = visual.RowAt(50).Right;
                snapshot = true;
            }
            if (snapshot)
            {
                Require(visual.RowAt(50).Left == frozenLeft && visual.RowAt(50).Right == frozenRight,
                    "Frozen world-space edges never move while the head advances");
                Require(visual.RowAt(50).Centre == visual.AnchorAt(50), "Frozen centre is the true trajectory");
            }
        }
        Require(movedVisually, "Dynamic ribbon has physical displacement");
        Require(widthChanged, "Ribbon rolls vary local width");
        Require(maxActive < 140 && visual.SimulatedNodesLastStep < 140, "Simulation work is bounded to the unfrozen suffix");
        Require(visual.FrozenCount > 900, "Old trajectory becomes static history");
        RibbonRow paused = visual.RowAt(visual.FrozenCount + 10);
        visual.Advance(0);
        Require(visual.RowAt(visual.FrozenCount + 10).Left == paused.Left, "Pause does not advance ribbon physics");
        visual.Complete();
        visual.Advance(1);
        Require(visual.FullyFrozen && visual.ActiveCount == 0, "Final tail settles and freezes after completion");
        for (int i = 0; i < visual.Count; i++)
            Require(visual.RowAt(i).Centre == visual.AnchorAt(i), "All permanent centres equal authoritative anchors");
        RibbonRow permanent = visual.RowAt(50);
        settings.width = 0.5f;
        settings.windAmplitude = 0.3f;
        visual.Advance(5);
        Require(visual.RowAt(50).Left == permanent.Left && visual.RowAt(50).Right == permanent.Right,
            "Changing wind or width cannot deform already frozen history");

        var calmSettings = new RibbonVisualSettings { windAmplitude = 0, inertiaStrength = 0, rollStrength = 0 };
        var calm = new RibbonVisualModel(calmSettings, Vector2.Zero);
        for (int frame = 1; frame <= 120; frame++)
        {
            calm.Record(new Vector2(frame * 0.02f, 0), frame / 120.0);
            calm.Advance(1.0 / 120);
        }
        for (int i = 0; i < calm.Count; i++)
            Require(calm.RowAt(i).Centre == calm.AnchorAt(i), "Zero wind and inertia leave the true path unchanged");
        return assertions;
    }
}

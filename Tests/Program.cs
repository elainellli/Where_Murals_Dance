using System;
using System.IO;
using WallDance;

internal static class Program
{
    private static int checks;

    private static void Near(double expected, double actual, string message, double tolerance = 1e-7)
    {
        if (double.IsNaN(actual) || Math.Abs(expected - actual) > tolerance)
            throw new Exception($"{message}: expected {expected}, got {actual}");
        checks++;
    }

    private static void True(bool value, string message)
    {
        if (!value) throw new Exception(message);
        checks++;
    }

    private static void Main()
    {
        var settings = new PrototypeSettings();
        var route = RouteProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "corridor.csv")));
        Near(645, route.Count, "Route is sampled from the supplied diagram");
        Near(0, route.X[0], "Route start");
        Near(15456, route.X[route.Count - 1], "Route end");
        Near(340.5, route.CentreAt(96), "Black-line initial centre", 1);
        Near(421.5, route.CentreAt(14496), "Black-line final centre", 1);
        for (int i = 0; i < route.Count; i++)
        {
            double centre = route.CentreAt(route.X[i]);
            Near(90, centre - route.Lower[i], "90 pixels below centreline");
            Near(90, route.Upper[i] - centre, "90 pixels above centreline");
        }
        Near(15456, settings.MapWidth, "Map extent");
        Near(14496, settings.EndX, "End X");
        double[] widths = { 2976, 3456, 3456, 5568 };
        for (int i = 0; i < 4; i++)
            Near(widths[i], PrototypeTimeline.SectionEdgeX(i + 1, settings) - PrototypeTimeline.SectionEdgeX(i, settings), "Section width");

        double demoEndY = double.NaN;
        int manualCollisions = -1;
        foreach (int fps in new[] { 15, 30, 60, 144 })
        {
            var run = new PrototypeRun(settings, route, true);
            var noInput = new PrototypeRun(settings, route, false);
            double previousCamera = -1;
            for (int frame = 0; frame <= fps * 60; frame++)
            {
                double time = (double)frame / fps;
                run.AdvanceTo(time, false);
                noInput.AdvanceTo(time, false);
                Near(96 + time * 240, run.Motion.X, "Constant horizontal speed");
                True(run.Motion.Y >= 140 && run.Motion.Y <= 940, "Player stays in world bounds");
                True(!route.Collides(run.Motion.X, run.Motion.Y, PrototypeSettings.HeadRadius), "Demo follows supplied corridor");
                double left = PrototypeTimeline.CameraLeft(time, settings);
                True(left >= previousCamera && left <= settings.MapWidth - 1920, "Camera moves right within map");
                previousCamera = left;
            }
            Near(0, run.Collisions.Count, "Demo completes without collisions");
            Near(960, run.Motion.X - previousCamera, "Ends at viewport centre");
            if (!double.IsNaN(demoEndY)) Near(demoEndY, run.Motion.Y, "Demo independent of render cadence", 1e-6);
            demoEndY = run.Motion.Y;
            True(noInput.Collisions.Count > 0, "Leaving route records collisions");
            Near(60, noInput.Motion.Time, "Collisions do not stop the run");
            Near(14496, noInput.Motion.X, "Collisions do not reset or slow progress");
            if (manualCollisions >= 0) Near(manualCollisions, noInput.Collisions.Count, "Contact count independent of FPS");
            manualCollisions = noInput.Collisions.Count;
        }

        var counter = new CollisionCounter();
        counter.Observe(false);
        counter.Observe(true);
        for (int i = 0; i < 100; i++) counter.Observe(true);
        Near(1, counter.Count, "Continuous contact counts once");
        counter.Observe(false);
        counter.Observe(true);
        Near(2, counter.Count, "Exit and re-enter counts a new collision");
        var restart = new PrototypeRun(settings, route, false);
        Near(0, restart.Collisions.Count, "Restart has zero collisions");
        True(!restart.Collisions.Touching, "Restart has no stale contact");

        var flat = new RouteProfile(new[] { 0.0, 100 }, new[] { 400.0, 400 }, new[] { 600.0, 600 });
        True(!flat.Collides(50, 500, 10), "Head inside corridor is clear");
        True(flat.Collides(50, 410, 10), "Head radius touches lower border");
        True(flat.Collides(50, 590, 10), "Head radius touches upper border");
        True(flat.Collides(50, 300, 10), "Outside region remains in contact");
        var slope = new RouteProfile(new[] { 0.0, 100 }, new[] { 400.0, 500 }, new[] { 600.0, 700 });
        True(slope.Collides(50, 463, 10), "Radius is tested against sloped segment normal");
        True(!slope.Collides(50, 465, 10), "Head clears sloped border");
        var notch = new RouteProfile(new[] { 0.0, 170, 180, 200, 210, 500 },
            new[] { 400.0, 400, 535, 535, 400, 400 }, new[] { 680.0, 680, 680, 680, 680, 680 });
        var longFrame = new PrototypeRun(settings, notch, false);
        longFrame.AdvanceTo(1, false);
        Near(1, longFrame.Collisions.Count, "Substeps detect contact crossed within one render frame");
        True(!longFrame.Collisions.Touching, "Head can leave collision region without correction");
        longFrame.AdvanceTo(1.4, false);
        Near(2, longFrame.Collisions.Count, "Returning to a collision region adds one new contact");
        longFrame.AdvanceTo(1.5, false);
        Near(2, longFrame.Collisions.Count, "Repeated contact after re-entry does not accumulate per frame");

        double startY = route.CentreAt(96);
        var held = new RibbonMotion(settings, startY);
        var released = new RibbonMotion(settings, startY);
        held.AdvanceTo(1, true);
        released.AdvanceTo(1, false);
        True(held.Y > startY && released.Y < startY, "Hold rises; release descends");
        Near(startY * 2, held.Y + released.Y, "Symmetric control");
        double oldY = held.Y;
        double oldVelocity = held.VerticalVelocity;
        held.AdvanceTo(1, false);
        Near(oldY, held.Y, "No teleport on direction change");
        Near(oldVelocity, held.VerticalVelocity, "No velocity jump on direction change");
        held.AdvanceTo(1.1, false);
        True(held.VerticalVelocity < oldVelocity, "Release turns smoothly");
        held.AdvanceTo(60, true);
        Near(940, held.Y, "Holding clamps at world top");
        released.AdvanceTo(60, false);
        Near(140, released.Y, "Releasing clamps at world bottom");

        var clock = new PrototypeSession();
        clock.Start(100);
        clock.Tick(112);
        clock.TogglePause(112);
        clock.Tick(900);
        Near(12, clock.Time, "Pause excludes wall time");
        clock.TogglePause(900);
        clock.Tick(914.4);
        Near(26.4, clock.Time, "Resume continues same timeline");
        clock.Tick(1000);
        Near(60, clock.Time, "Clock clamps after long frame");
        True(!clock.Running, "Clock stops at completion");
        clock.Start(2000);
        Near(0, clock.Time, "Restart clears elapsed time");
        True(clock.Running, "Restart runs clock");
        foreach (double invalid in new[] { 0, -1, double.NaN, double.PositiveInfinity })
        {
            bool rejected = false;
            try { new RibbonMotion(new PrototypeSettings { turnResponse = invalid }, startY); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            True(rejected, "Reject invalid settings");
        }
        Console.WriteLine($"PASS: {checks} assertions — supplied route, circle/border contact, collision counting, no failure, 15/30/60/144 FPS, camera and clock.");
        Console.WriteLine($"PASS: {RibbonVisualChecks.Run(route)} ribbon assertions — physical suffix, immutable history, pinned head, width, pause and independent gameplay.");
    }
}

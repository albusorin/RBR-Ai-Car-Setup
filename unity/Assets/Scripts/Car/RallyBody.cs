using System.Collections.Generic;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>Materials for the built-in rally body.</summary>
    public struct RallyPalette
    {
        public Material Paint, Glass, Trim, WheelWell, StripeA, StripeB, Lamp, TailLight, Plate, Cage, Seat;
    }

    /// <summary>
    /// Builds an original classic rally saloon from procedural meshes: a boxy two-door three-box body
    /// lofted from cross-sections, with wheel arches cut into it, bolt-on box flares, a four-lamp pod,
    /// bumpers, mud flaps, a roof vent, mirrors, stripes along the top, and a roll cage and seats inside.
    /// Everything is sized from CarDimensions, so changing the wheelbase or body size reshapes it.
    ///
    /// Coordinates are in the car's space: +X right, +Y up, +Z forward, ground at Y = 0.
    /// The body loft is checked to have outward-facing triangles in Unity's winding convention.
    /// </summary>
    public static class RallyBody
    {
        private static readonly float[] ArchAngles = { 0f, 36f, 72f, 108f, 144f, 180f }; // angular, "box flare" arches

        /// <param name="body">The Body transform (moves with ride height); everything is created under it.</param>
        /// <param name="bodyRenderers">Receives the outer body parts, which the Body toggle hides.</param>
        /// <param name="interiorRenderers">Receives the cage and seats, which stay visible with the body hidden.</param>
        public static void Build(Transform body, CarDimensions d, RallyPalette palette,
                                 List<Renderer> bodyRenderers, List<Renderer> interiorRenderers)
        {
            var shape = new Shape(d);

            bodyRenderers.Add(MeshPart("Shell", body, BuildShell(shape), palette.Paint, palette.Glass, palette.Trim));
            bodyRenderers.Add(MeshPart("Stripes", body, BuildStripes(shape), palette.StripeA, palette.StripeB));

            foreach (bool front in new[] { true, false })
            {
                float axleZ = front ? d.FrontAxleZ : d.RearAxleZ;
                float halfTrack = front ? d.frontHalfTrack : d.rearHalfTrack;
                string axle = front ? "Front" : "Rear";

                // Dark block filling the arch cut-outs, so they read as wheel wells.
                float well = halfTrack - d.wheelWidth * 0.5f - 0.02f;
                float archTop = d.wheelRadius + shape.ArchRadius - 0.005f;
                bodyRenderers.Add(Box("WheelWells" + axle, body,
                    new Vector3(0f, (d.groundClearance + archTop) * 0.5f, axleZ),
                    new Vector3(2f * well, archTop - d.groundClearance, 2f * shape.ArchRadius * 0.97f), palette.WheelWell));

                var flare = BuildFlare(shape, axleZ, halfTrack);
                bodyRenderers.Add(MeshPart("Flare" + axle + "R", body, flare, palette.Paint));
                bodyRenderers.Add(MeshPart("Flare" + axle + "L", body, flare, palette.Paint, mirror: true));

                var flapPosition = new Vector3(halfTrack, 0.22f, axleZ - shape.ArchRadius - 0.04f);
                var flapSize = new Vector3(d.wheelWidth + 0.08f, 0.34f, 0.012f);
                bodyRenderers.Add(Box("MudFlap" + axle + "R", body, flapPosition, flapSize, palette.Trim));
                bodyRenderers.Add(Box("MudFlap" + axle + "L", body, Mirror(flapPosition), flapSize, palette.Trim));
            }

            AddFront(body, shape, palette, bodyRenderers);
            AddRear(body, shape, palette, bodyRenderers);
            AddDetails(body, shape, palette, bodyRenderers);
            AddInterior(body, shape, palette, interiorRenderers);
        }

        // ------------------------------------------------------------------ the body's shape

        /// <summary>Side profile of the body as key cross-sections from the tail (index 0) to the nose.</summary>
        private sealed class Shape
        {
            public readonly CarDimensions D;
            public readonly float HalfWidth, Belt, Roof, RoofHalfWidth, Tail, Nose;
            public readonly float RearScreenBase, RoofRear, RoofFront, WindscreenBase, BPillarFrom, BPillarTo;
            public readonly float ArchRadius;
            public readonly Station[] Stations;

            // Intervals between stations whose top surface is glass (rear screen, windscreen),
            // and the one whose side glass is painted instead (the C-pillar).
            public const int RearScreenInterval = 2, WindscreenInterval = 4, CPillarInterval = 2;

            public Shape(CarDimensions d)
            {
                D = d;
                HalfWidth = d.bodyWidth * 0.5f;
                Belt = d.groundClearance + d.bodyHeight * 0.97f;
                Roof = d.groundClearance + d.bodyHeight + d.cabinHeight;
                RoofHalfWidth = d.cabinWidth * 0.5f * 0.84f;
                Tail = d.bodyOffset - d.bodyLength * 0.5f;
                Nose = d.bodyOffset + d.bodyLength * 0.5f;
                RearScreenBase = d.cabinOffset - d.cabinLength * 0.50f;
                RoofRear = d.cabinOffset - d.cabinLength * 0.30f;
                RoofFront = d.cabinOffset + d.cabinLength * 0.20f;
                WindscreenBase = d.cabinOffset + d.cabinLength * 0.50f;
                float pillar = Mathf.Lerp(RoofRear, RoofFront, 0.42f);
                BPillarFrom = pillar - 0.035f;
                BPillarTo = pillar + 0.035f;
                ArchRadius = d.wheelRadius + 0.07f;

                float gc = d.groundClearance, w = HalfWidth;
                Stations = new[]
                {
                    new Station(Tail,           gc + 0.10f, gc + 0.50f,  null,        w - 0.07f, null),
                    new Station(Tail + 0.07f,   gc + 0.02f, gc + 0.57f,  null,        w - 0.01f, null),
                    new Station(RearScreenBase, gc,         Belt - 0.02f, null,        w,         null),
                    new Station(RoofRear,       gc,         Belt,        Roof,        w,         RoofHalfWidth),
                    new Station(RoofFront,      gc,         Belt,        Roof - 0.01f, w,        RoofHalfWidth),
                    new Station(WindscreenBase, gc,         Belt,        null,        w,         null),
                    new Station(Nose - 0.12f,   gc,         Belt - 0.05f, null,        w - 0.01f, null),
                    new Station(Nose,           gc + 0.07f, Belt - 0.15f, null,        w - 0.05f, null),
                };
            }

            /// <summary>Index of the station interval containing z.</summary>
            public int IntervalAt(float z)
            {
                for (int i = 0; i < Stations.Length - 2; i++)
                    if (z < Stations[i + 1].Z) return i;
                return Stations.Length - 2;
            }

            /// <summary>The cross-section at z, interpolated between stations.</summary>
            public Section SectionAt(float z)
            {
                int i = IntervalAt(z);
                var a = Stations[i];
                var b = Stations[i + 1];
                float t = Mathf.Approximately(a.Z, b.Z) ? 0f : Mathf.Clamp01((z - a.Z) / (b.Z - a.Z));

                var s = new Section
                {
                    Bottom = Mathf.Lerp(a.Bottom, b.Bottom, t),
                    Belt = Mathf.Lerp(a.Belt, b.Belt, t),
                    Shoulder = Mathf.Lerp(a.Shoulder, b.Shoulder, t),
                    Top = Mathf.Lerp(a.Top ?? a.Belt, b.Top ?? b.Belt, t),
                    TopHalfWidth = Mathf.Lerp(a.TopHalfWidth ?? a.Shoulder - 0.03f, b.TopHalfWidth ?? b.Shoulder - 0.03f, t)
                };

                // Wheel arches: the bottom edge follows the arch, leaving a thin strip below the belt.
                float? arch = ArchHeight(z);
                if (arch.HasValue) s.Bottom = Mathf.Max(s.Bottom, Mathf.Min(arch.Value, s.Belt - 0.05f));
                s.Top = Mathf.Max(s.Top, s.Belt);
                return s;
            }

            /// <summary>Height of the angular arch outline at z, or null when z is not over a wheel.</summary>
            private float? ArchHeight(float z)
            {
                foreach (float axleZ in new[] { D.FrontAxleZ, D.RearAxleZ })
                {
                    for (int k = 0; k < ArchAngles.Length - 1; k++)
                    {
                        Vector2 p = ArchPoint(axleZ, ArchAngles[k]);      // nearer the front
                        Vector2 q = ArchPoint(axleZ, ArchAngles[k + 1]);  // nearer the rear
                        if (z <= p.x + 1e-5f && z >= q.x - 1e-5f)
                        {
                            float t = Mathf.Approximately(p.x, q.x) ? 0f : (z - p.x) / (q.x - p.x);
                            return Mathf.Lerp(p.y, q.y, t);
                        }
                    }
                }
                return null;
            }

            /// <summary>(z, y) of an arch corner; angle 0 is the front of the arch, 180 the rear.</summary>
            public Vector2 ArchPoint(float axleZ, float degrees)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector2(axleZ + ArchRadius * Mathf.Cos(a), D.wheelRadius + ArchRadius * Mathf.Sin(a));
            }

            /// <summary>Every z where the loft needs a cross-section: stations, arch corners and pillar edges.</summary>
            public List<float> SampleZ()
            {
                var zs = new List<float>();
                foreach (var s in Stations) zs.Add(s.Z);
                foreach (float axleZ in new[] { D.FrontAxleZ, D.RearAxleZ })
                {
                    zs.Add(axleZ + ArchRadius + 0.003f); // just outside the arch: full-height body
                    zs.Add(axleZ - ArchRadius - 0.003f);
                    foreach (float angle in ArchAngles) zs.Add(ArchPoint(axleZ, angle).x);
                }
                zs.Add(BPillarFrom);
                zs.Add(BPillarTo);

                zs.RemoveAll(z => z < Tail || z > Nose);
                zs.Sort();
                for (int i = zs.Count - 1; i > 0; i--)
                    if (zs[i] - zs[i - 1] < 1e-4f) zs.RemoveAt(i);
                return zs;
            }

            /// <summary>
            /// The 12-point outline of a cross-section, right side bottom to top, then the left side
            /// top to bottom. The greenhouse points collapse onto the shoulder where there is no cabin.
            /// </summary>
            public Vector3[] Ring(float z)
            {
                var s = SectionAt(z);
                float bottomHalfWidth = s.Shoulder - 0.04f; // slight tuck-under
                float side = s.Belt - s.Bottom;
                float bottomChamfer = Mathf.Min(0.05f, side * 0.3f);
                float shoulderChamfer = Mathf.Min(0.035f, side * 0.3f);
                float topHalfWidth = Mathf.Min(s.TopHalfWidth, s.Shoulder - shoulderChamfer);
                float glass = s.Top - s.Belt;
                float gutter = Mathf.Min(0.03f, glass);

                var right = new[]
                {
                    new Vector2(bottomHalfWidth - bottomChamfer, s.Bottom),
                    new Vector2(bottomHalfWidth, s.Bottom + bottomChamfer),
                    new Vector2(s.Shoulder, s.Belt - shoulderChamfer),
                    new Vector2(s.Shoulder - shoulderChamfer, s.Belt),
                    new Vector2(topHalfWidth, s.Belt + glass - gutter),
                    new Vector2(topHalfWidth - Mathf.Min(0.05f, glass * 1.5f), s.Belt + glass),
                };

                var ring = new Vector3[12];
                for (int k = 0; k < 6; k++)
                {
                    ring[k] = new Vector3(right[k].x, right[k].y, z);
                    ring[11 - k] = new Vector3(-right[k].x, right[k].y, z);
                }
                return ring;
            }
        }

        private readonly struct Station
        {
            public Station(float z, float bottom, float belt, float? top, float shoulder, float? topHalfWidth)
            {
                Z = z;
                Bottom = bottom;
                Belt = belt;
                Top = top;
                Shoulder = shoulder;
                TopHalfWidth = topHalfWidth;
            }

            public float Z { get; }
            public float Bottom { get; }
            public float Belt { get; }

            /// <summary>Roof height; null where there is no greenhouse (hood, trunk).</summary>
            public float? Top { get; }

            public float Shoulder { get; }
            public float? TopHalfWidth { get; }
        }

        private struct Section
        {
            public float Bottom, Belt, Top, Shoulder, TopHalfWidth;
        }

        // ------------------------------------------------------------------ meshes

        private const int PaintSubmesh = 0, GlassSubmesh = 1, TrimSubmesh = 2;

        /// <summary>The body loft: quads between consecutive cross-sections, plus flat caps at both ends.</summary>
        private static Mesh BuildShell(Shape shape)
        {
            var mesh = new MeshBuilder(3);
            var zs = shape.SampleZ();
            var rings = new List<Vector3[]>();
            foreach (float z in zs) rings.Add(shape.Ring(z));

            for (int i = 0; i < rings.Count - 1; i++)
            {
                Vector3[] a = rings[i], b = rings[i + 1];
                float mid = (zs[i] + zs[i + 1]) * 0.5f;
                int interval = shape.IntervalAt(mid);
                bool bPillar = mid > shape.BPillarFrom && mid < shape.BPillarTo;

                for (int s = 0; s < 12; s++)
                {
                    int next = (s + 1) % 12;
                    int submesh = PaintSubmesh;
                    if (s == 3 || s == 7)
                        submesh = interval == Shape.CPillarInterval || bPillar ? PaintSubmesh : GlassSubmesh; // side windows
                    else if (s == 5 && (interval == Shape.RearScreenInterval || interval == Shape.WindscreenInterval))
                        submesh = GlassSubmesh; // rear screen and windscreen
                    else if (s == 11)
                        submesh = TrimSubmesh; // floor

                    mesh.AddQuad(a[s], a[next], b[next], b[s], submesh);
                }
            }

            AddCap(mesh, rings[0], facingFront: false);
            AddCap(mesh, rings[rings.Count - 1], facingFront: true);
            return mesh.Build("RallyShell");
        }

        /// <summary>Flat cap: a fan from the outline's centre, wound to face away from the body.</summary>
        private static void AddCap(MeshBuilder mesh, Vector3[] ring, bool facingFront)
        {
            var centre = Vector3.zero;
            foreach (var p in ring) centre += p;
            centre /= ring.Length;

            for (int s = 0; s < ring.Length; s++)
            {
                Vector3 a = ring[s], b = ring[(s + 1) % ring.Length];
                if (facingFront) mesh.AddTriangle(centre, a, b, PaintSubmesh);
                else mesh.AddTriangle(centre, b, a, PaintSubmesh);
            }
        }

        /// <summary>
        /// Two stripes each side of the centre line along the hood, roof and trunk lid, just above the
        /// surface. Skipped over the windscreen and rear screen.
        /// </summary>
        private static Mesh BuildStripes(Shape shape)
        {
            var mesh = new MeshBuilder(2);
            var zs = shape.SampleZ();
            var bands = new[] { (0.05f, 0.17f, 0), (0.19f, 0.23f, 1) }; // (inner x, outer x, submesh)

            for (int i = 0; i < zs.Count - 1; i++)
            {
                float za = zs[i], zb = zs[i + 1];
                int interval = shape.IntervalAt((za + zb) * 0.5f);
                if (interval == Shape.RearScreenInterval || interval == Shape.WindscreenInterval) continue;

                float ya = shape.SectionAt(za).Top + 0.004f;
                float yb = shape.SectionAt(zb).Top + 0.004f;
                foreach (var (inner, outer, submesh) in bands)
                {
                    // Right stripe; normals point up.
                    mesh.AddQuad(new Vector3(inner, ya, za), new Vector3(inner, yb, zb),
                                 new Vector3(outer, yb, zb), new Vector3(outer, ya, za), submesh);
                    // Left stripe, mirrored.
                    mesh.AddQuad(new Vector3(-outer, ya, za), new Vector3(-outer, yb, zb),
                                 new Vector3(-inner, yb, zb), new Vector3(-inner, ya, za), submesh);
                }
            }
            return mesh.Build("RallyStripes");
        }

        /// <summary>
        /// A bolt-on box flare over the right wheel: an angular band following the arch, from the body
        /// side out past the tyre. The left one is the same mesh with a mirrored transform.
        /// </summary>
        private static Mesh BuildFlare(Shape shape, float axleZ, float halfTrack)
        {
            var mesh = new MeshBuilder(1);
            float x0 = shape.HalfWidth - 0.03f;
            float x1 = halfTrack + shape.D.wheelWidth * 0.5f + 0.035f;
            float inner = shape.ArchRadius + 0.005f;
            float outer = shape.ArchRadius + 0.075f;

            Vector3 P(float radius, float degrees, float x)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector3(x, shape.D.wheelRadius + radius * Mathf.Sin(a), axleZ + radius * Mathf.Cos(a));
            }

            for (int k = 0; k < ArchAngles.Length - 1; k++)
            {
                float a = ArchAngles[k], b = ArchAngles[k + 1];
                mesh.AddQuad(P(outer, a, x0), P(outer, a, x1), P(outer, b, x1), P(outer, b, x0), 0); // top surface, faces away from the wheel
                mesh.AddQuad(P(inner, a, x1), P(inner, a, x0), P(inner, b, x0), P(inner, b, x1), 0); // underside, faces the wheel
                mesh.AddQuad(P(inner, a, x1), P(inner, b, x1), P(outer, b, x1), P(outer, a, x1), 0); // outer edge, faces +X
            }

            // Ends of the band: both lie flat at wheel-centre height and face down.
            mesh.AddQuad(P(inner, 0f, x0), P(inner, 0f, x1), P(outer, 0f, x1), P(outer, 0f, x0), 0);
            mesh.AddQuad(P(inner, 180f, x1), P(inner, 180f, x0), P(outer, 180f, x0), P(outer, 180f, x1), 0);
            return mesh.Build("BoxFlare");
        }

        // ------------------------------------------------------------------ parts

        private static void AddFront(Transform body, Shape s, RallyPalette p, List<Renderer> renderers)
        {
            float gc = s.D.groundClearance, nose = s.Nose;

            renderers.Add(Box("Grille", body, new Vector3(0f, gc + 0.27f, nose + 0.004f), new Vector3(1.0f, 0.18f, 0.01f), p.WheelWell));
            renderers.Add(Box("Headlight R", body, new Vector3(0.56f, gc + 0.30f, nose + 0.006f), new Vector3(0.14f, 0.10f, 0.01f), p.Lamp));
            renderers.Add(Box("Headlight L", body, new Vector3(-0.56f, gc + 0.30f, nose + 0.006f), new Vector3(0.14f, 0.10f, 0.01f), p.Lamp));

            // Four-lamp pod across the grille.
            renderers.Add(Box("LampPodBar", body, new Vector3(0f, gc + 0.27f, nose + 0.05f), new Vector3(1.06f, 0.06f, 0.06f), p.Trim));
            var facingForward = Quaternion.Euler(90f, 0f, 0f); // cylinder axis from Y to Z
            foreach (float x in new[] { -0.39f, -0.13f, 0.13f, 0.39f })
            {
                renderers.Add(Cylinder("Lamp", body, new Vector3(x, gc + 0.29f, nose + 0.09f), 0.17f, 0.07f, p.Trim, facingForward));
                renderers.Add(Cylinder("LampLens", body, new Vector3(x, gc + 0.29f, nose + 0.127f), 0.136f, 0.006f, p.Lamp, facingForward));
            }

            renderers.Add(Box("BumperFront", body, new Vector3(0f, gc + 0.07f, nose + 0.03f), new Vector3(s.HalfWidth * 2f - 0.04f, 0.08f, 0.08f), p.Trim));
            renderers.Add(Box("Splitter", body, new Vector3(0f, gc - 0.02f, nose - 0.10f), new Vector3(s.HalfWidth * 2f - 0.10f, 0.012f, 0.35f), p.Trim));
        }

        private static void AddRear(Transform body, Shape s, RallyPalette p, List<Renderer> renderers)
        {
            float gc = s.D.groundClearance, tail = s.Tail;

            renderers.Add(Box("BumperRear", body, new Vector3(0f, gc + 0.11f, tail - 0.03f), new Vector3(s.HalfWidth * 2f - 0.10f, 0.08f, 0.08f), p.Trim));
            var lightSize = new Vector3(0.24f, 0.10f, 0.01f);
            var light = new Vector3(s.HalfWidth - 0.20f, s.Belt - 0.20f, tail - 0.004f);
            renderers.Add(Box("TailLight R", body, light, lightSize, p.TailLight));
            renderers.Add(Box("TailLight L", body, Mirror(light), lightSize, p.TailLight));
            renderers.Add(Box("RearPlate", body, new Vector3(0f, s.Belt - 0.22f, tail - 0.004f), new Vector3(0.36f, 0.09f, 0.01f), p.Plate));

            var sideways = Quaternion.Euler(90f, 0f, 0f);
            renderers.Add(Cylinder("Exhaust", body, new Vector3(0.42f, gc + 0.02f, tail - 0.05f), 0.07f, 0.24f, p.Trim, sideways));
        }

        private static void AddDetails(Transform body, Shape s, RallyPalette p, List<Renderer> renderers)
        {
            // Side stripe along the shoulder, between the narrowing nose and tail.
            float from = s.Stations[1].Z + 0.05f, to = s.Stations[6].Z - 0.05f;
            var stripe = new Vector3(s.HalfWidth + 0.003f, s.Belt - 0.055f, (from + to) * 0.5f);
            var stripeSize = new Vector3(0.004f, 0.025f, to - from);
            renderers.Add(Box("SideStripe R", body, stripe, stripeSize, p.StripeA));
            renderers.Add(Box("SideStripe L", body, Mirror(stripe), stripeSize, p.StripeA));

            // Door number plates (blank, ready for a decal).
            var plate = new Vector3(s.HalfWidth + 0.004f, s.Belt - 0.20f, s.D.cabinOffset + 0.15f);
            var plateSize = new Vector3(0.004f, 0.20f, 0.34f);
            renderers.Add(Box("DoorPlate R", body, plate, plateSize, p.Plate));
            renderers.Add(Box("DoorPlate L", body, Mirror(plate), plateSize, p.Plate));

            var mirror = new Vector3(s.HalfWidth + 0.06f, s.Belt + 0.10f, s.WindscreenBase - 0.10f);
            renderers.Add(Box("Mirror R", body, mirror, new Vector3(0.08f, 0.06f, 0.10f), p.Trim));
            renderers.Add(Box("Mirror L", body, Mirror(mirror), new Vector3(0.08f, 0.06f, 0.10f), p.Trim));

            renderers.Add(Box("RoofVent", body, new Vector3(0f, s.Roof + 0.02f, s.RoofFront - 0.25f), new Vector3(0.26f, 0.05f, 0.20f), p.Trim));
        }

        /// <summary>Roll cage and seats. Hidden by the opaque glass, visible when the body is hidden.</summary>
        private static void AddInterior(Transform body, Shape s, RallyPalette p, List<Renderer> renderers)
        {
            float floor = s.D.groundClearance + 0.06f;
            float top = s.Roof - 0.05f;
            float mainZ = (s.BPillarFrom + s.BPillarTo) * 0.5f;
            float frontZ = s.RoofFront - 0.04f;
            float hoopX = s.RoofHalfWidth - 0.08f;
            float footX = s.HalfWidth - 0.12f;
            float footZ = s.WindscreenBase - 0.12f;
            float stayX = s.HalfWidth - 0.15f;
            float stayZ = s.RearScreenBase + 0.15f;

            void Tube(string name, Vector3 a, Vector3 b) =>
                renderers.Add(TubeBetween(name, body, a, b, 0.032f, p.Cage));

            foreach (float side in new[] { 1f, -1f })
            {
                Tube("CageMainHoop", new Vector3(side * hoopX, floor, mainZ), new Vector3(side * hoopX, top, mainZ));
                Tube("CageAPillar", new Vector3(side * footX, s.Belt - 0.02f, footZ), new Vector3(side * hoopX, top, frontZ));
                Tube("CageRoofRail", new Vector3(side * hoopX, top, frontZ), new Vector3(side * hoopX, top, mainZ));
                Tube("CageRearStay", new Vector3(side * hoopX, top, mainZ), new Vector3(side * stayX, s.Belt - 0.06f, stayZ));
            }
            Tube("CageMainTop", new Vector3(-hoopX, top, mainZ), new Vector3(hoopX, top, mainZ));
            Tube("CageFrontTop", new Vector3(-hoopX, top, frontZ), new Vector3(hoopX, top, frontZ));
            Tube("CageDiagonal", new Vector3(-hoopX, floor, mainZ), new Vector3(hoopX, top, mainZ));

            foreach (float side in new[] { 1f, -1f })
            {
                float seatZ = mainZ + 0.45f;
                renderers.Add(Box("SeatBase", body, new Vector3(side * 0.30f, s.D.groundClearance + 0.18f, seatZ),
                    new Vector3(0.42f, 0.10f, 0.42f), p.Seat));
                var back = Primitives.Create(PrimitiveType.Cube, "SeatBack", body,
                    new Vector3(side * 0.30f, s.D.groundClearance + 0.48f, seatZ - 0.22f),
                    new Vector3(0.42f, 0.56f, 0.10f), p.Seat, Quaternion.Euler(-12f, 0f, 0f));
                renderers.Add(back.GetComponent<Renderer>());
            }
        }

        // ------------------------------------------------------------------ helpers

        private static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        private static Renderer Box(string name, Transform parent, Vector3 position, Vector3 size, Material material) =>
            Primitives.Create(PrimitiveType.Cube, name, parent, position, size, material).GetComponent<Renderer>();

        /// <param name="diameter">Unity cylinders are 1 unit across and 2 units tall.</param>
        private static Renderer Cylinder(string name, Transform parent, Vector3 position, float diameter, float length,
                                         Material material, Quaternion rotation) =>
            Primitives.Create(PrimitiveType.Cylinder, name, parent, position,
                new Vector3(diameter, length * 0.5f, diameter), material, rotation).GetComponent<Renderer>();

        private static Renderer TubeBetween(string name, Transform parent, Vector3 localA, Vector3 localB, float diameter, Material material)
        {
            var tube = Primitives.Create(PrimitiveType.Cylinder, name, parent, Vector3.zero, Vector3.one, material);
            Vector3 direction = localB - localA;
            tube.localPosition = (localA + localB) * 0.5f;
            tube.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
            tube.localScale = new Vector3(diameter, direction.magnitude * 0.5f, diameter);
            return tube.GetComponent<Renderer>();
        }

        /// <summary>A GameObject showing a mesh; with <paramref name="mirror"/> it is flipped to the car's left side.</summary>
        private static Renderer MeshPart(string name, Transform parent, Mesh mesh, params Material[] materials) =>
            MeshPart(name, parent, mesh, materials, false);

        private static Renderer MeshPart(string name, Transform parent, Mesh mesh, Material material, bool mirror) =>
            MeshPart(name, parent, mesh, new[] { material }, mirror);

        private static Renderer MeshPart(string name, Transform parent, Mesh mesh, Material[] materials, bool mirror)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            // A negative scale mirrors the mesh; Unity flips the face culling to match.
            if (mirror) go.transform.localScale = new Vector3(-1f, 1f, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            return renderer;
        }

        /// <summary>Collects flat-shaded triangles (each with its own vertices) into submeshes.</summary>
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<int>[] _triangles;

            public MeshBuilder(int submeshes)
            {
                _triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) _triangles[i] = new List<int>();
            }

            /// <summary>Quad a-b-c-d, wound so cross(b - a, c - a) is the outward normal (Unity's front face).</summary>
            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int submesh)
            {
                AddTriangle(a, b, c, submesh);
                AddTriangle(a, c, d, submesh);
            }

            public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, int submesh)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) return; // collapsed greenhouse slivers
                int start = _vertices.Count;
                _vertices.Add(a);
                _vertices.Add(b);
                _vertices.Add(c);
                _triangles[submesh].Add(start);
                _triangles[submesh].Add(start + 1);
                _triangles[submesh].Add(start + 2);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.subMeshCount = _triangles.Length;
                for (int i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i);
                mesh.RecalculateNormals(); // separate vertices per triangle → crisp, flat-shaded panels
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}

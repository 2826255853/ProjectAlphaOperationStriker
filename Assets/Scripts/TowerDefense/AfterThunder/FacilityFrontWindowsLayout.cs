using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    // Dimensions in the shared facade's gate-relative coordinate frame.
    public static class FacilityFrontWindowsLayout
    {
        public const string GroupName = "Front Maintenance Platforms";
        public const string BeamName = "Grapple Beam";
        public const string DeckName = "Grate";
        public const float Floor = 6.4f;
        public const float Header = 9.555f;
        public const float OpeningWidth = 2.4f;
        public const float DeckWidth = 4f;
        public const float FrontClearWidth = 3f;
        public const float WallFace = -1.1f;
        public const float DeckFront = WallFace - 2f;
        public const float DeckBack = -.08f;
        public const float BeamDepth = .24f;
        public const float BeamHeight = .23f;
        public const float SideRailX = 1.94f;
        public static readonly float[] Centers = { -24f, 0f, 24f };

        public static string PlatformName(float x) =>
            x < 0 ? "West Maintenance Platform" :
            x > 0 ? "East Maintenance Platform" : "Center Maintenance Platform";

        public static void Apply(Transform facade, Material steel, Material yellow)
        {
            if (facade.Find(GroupName)) return;
            foreach (Transform part in facade.Cast<Transform>().ToArray())
            {
                switch (part.name)
                {
                    case "Eaves":
                        Cut(part, DeckWidth, false, Centers);
                        break;
                    case "Lower cladding":
                    case "Interior sill":
                    case "Sill":
                    case "Transom":
                    case "Clerestory":
                    case "Rear mullion":
                        Cut(part, OpeningWidth, false, Centers);
                        break;
                    case "Seam":
                    case "High bay":
                        Cut(part, OpeningWidth, true, Centers);
                        break;
                }
            }

            var group = new GameObject(GroupName).transform;
            group.SetParent(facade, false);
            foreach (float x in Centers)
            {
                var platform = new GameObject(PlatformName(x)).transform;
                platform.SetParent(group, false);
                platform.localPosition = new Vector3(x, Floor, 0);
                BuildPlatform(platform, steel, yellow);
            }
        }

        // Preserve the existing object for the first retained piece. Keep upper
        // cladding and vertical trims continuous above the original window head.
        private static void Cut(Transform part, float width, bool preserveTop, float[] centers)
        {
            Vector3 position = part.localPosition;
            Vector3 size = part.localScale;
            float left = position.x - size.x * .5f;
            float right = position.x + size.x * .5f;
            float bottom = position.y - size.y * .5f;
            float top = position.y + size.y * .5f;
            if (!centers.Any(x => left < x + width * .5f && right > x - width * .5f)) return;

            bool used = false;
            void Piece(float a, float b, float low, float high)
            {
                if (b - a < .004f || high - low < .004f) return;
                Transform piece = used ? Object.Instantiate(part, part.parent, false) : part;
                piece.name = part.name;
                piece.localPosition = new Vector3((a + b) * .5f, (low + high) * .5f, position.z);
                piece.localScale = new Vector3(b - a, high - low, size.z);
                used = true;
            }

            float split = preserveTop ? Mathf.Min(top, Header) : top;
            if (preserveTop) Piece(left, right, split, top);
            float cursor = left;
            foreach (float x in centers)
            {
                if (left >= x + width * .5f || right <= x - width * .5f) continue;
                Piece(cursor, Mathf.Max(cursor, x - width * .5f), bottom, split);
                cursor = Mathf.Min(right, x + width * .5f);
            }
            Piece(cursor, right, bottom, split);
            if (used) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) Object.DestroyImmediate(part.gameObject);
            else
#endif
            {
                part.gameObject.SetActive(false);
                Object.Destroy(part.gameObject);
            }
        }

        private static void BuildPlatform(Transform platform, Material steel, Material yellow)
        {
            Transform Box(Transform parent, string name, float x, float y, float z,
                float w, float h, float d, Material material)
            {
                var part = new GameObject(name).transform;
                part.SetParent(parent, false);
                part.localPosition = new Vector3(x, y, z);
                part.localScale = new Vector3(w, h, d);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
                return part;
            }

            float beamCenter = DeckFront + BeamDepth * .5f;
            float grateFront = DeckFront + BeamDepth;
            float grateLength = DeckBack - grateFront;
            float grateCenter = (grateFront + DeckBack) * .5f;
            Box(platform, BeamName, 0, -BeamHeight * .5f, beamCenter, DeckWidth, BeamHeight, BeamDepth, steel);
            var grate = new GameObject(DeckName).transform;
            grate.SetParent(platform, false);
            for (int i = 0; i <= 18; i++)
                Box(grate, "Cross bar", 0, -.035f, Mathf.Lerp(grateFront + .025f, DeckBack - .025f, i / 18f),
                    DeckWidth, .07f, .05f, steel);
            for (int i = -4; i <= 4; i++)
                Box(grate, "Bearing bar", i * .485f, -.034f, grateCenter, .038f, .067f, grateLength, steel);

            for (int i = -7; i <= 7; i++)
            {
                var stripe = Box(platform, "Beam hazard stripe", i * .249f, -.115f, DeckFront - .002f,
                    .13f, .157f, .004f, yellow);
                stripe.localRotation = Quaternion.Euler(0, 0, -29);
            }
            Box(platform, "Deck edge warning", 0, .001f, DeckFront + .19f, 2.96f, .002f, .045f, yellow);

            foreach (int side in new[] { -1, 1 })
            {
                Box(platform, "Guard top", side * SideRailX, .94f, -1.83f, .10f, .09f, 2.34f, steel);
                Box(platform, "Guard midrail", side * SideRailX, .48f, -1.83f, .08f, .07f, 2.34f, steel);
                float returnWidth = (DeckWidth - FrontClearWidth) * .5f;
                Box(platform, "Guard return", side * (FrontClearWidth * .5f + returnWidth * .5f),
                    .94f, -2.98f, returnWidth, .09f, .10f, steel);
                foreach (float z in new[] { -.69f, -1.86f, -2.98f })
                    Box(platform, "Guard post", side * SideRailX, .47f, z, .09f, .94f, .09f, steel);
                Box(platform, "Return post", side * (FrontClearWidth * .5f + .04f),
                    .47f, -2.98f, .08f, .94f, .08f, steel);

                float jambHeight = Header - Floor;
                Box(platform, "Maintenance jamb", side * (OpeningWidth * .5f + .045f),
                    jambHeight * .5f, -.57f, .09f, jambHeight, .32f, steel);
                Box(platform, "Open sliding door", side * (OpeningWidth * .5f + .70f),
                    jambHeight * .5f, -.78f, 1.22f, jambHeight - .07f, .085f, steel);
                Box(platform, "Door stiffener", side * (OpeningWidth * .5f + .70f),
                    1.06f, -.832f, 1.08f, .09f, .025f, steel);
                Box(platform, "Door handle", side * (OpeningWidth * .5f + .21f),
                    1.19f, -.853f, .085f, .28f, .04f, yellow);

                Vector3 heel = new Vector3(side * 1.79f, -.90f, WallFace);
                Vector3 toe = new Vector3(side * 1.79f, -.17f, -2.87f);
                Vector3 center = (heel + toe) * .5f;
                var brace = Box(platform, "Diagonal brace", center.x, center.y, center.z,
                    .19f, .16f, Vector3.Distance(heel, toe), steel);
                brace.localRotation = Quaternion.LookRotation(toe - heel, Vector3.up);
            }
            Box(platform, "Door top track", 0f, Header - Floor + .05f, -.78f, 5.21f, .10f, .12f, steel);
        }
    }
}


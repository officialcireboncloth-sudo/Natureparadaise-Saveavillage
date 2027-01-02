using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The island as it is drawn on the plan picture: every number here is a pixel of that picture (1448 x 1086, y down).
// To move a road or the coast, change its points and run "Nature Paradise/Map/Buat Pulau Prototipe" again.
internal static partial class PulauPrototipe
{
    const float Metre = .2f;            // metres per pixel
    const float RoadWidth = 20f;

    static Vector2[] P(params float[] v) => Enumerable.Range(0, v.Length / 2).Select(i => new Vector2(v[i * 2], v[i * 2 + 1])).ToArray();

    static readonly Vector2[] Coast = P(
        592,74, 640,66, 690,58, 750,58, 800,62, 845,64, 880,58, 908,52, 950,40, 1000,55, 1040,85, 1066,128, 1110,143,
        1155,124, 1200,126, 1245,144, 1290,168, 1332,200, 1364,242, 1384,292, 1400,340, 1406,385, 1412,430, 1415,490, 1410,540, 1400,590, 1387,640,
        1385,690, 1366,735, 1352,775, 1344,818, 1326,856, 1288,890, 1232,898, 1172,902, 1122,916, 1088,940, 1060,966, 1034,980, 1000,986, 960,996,
        905,1015, 860,1030, 800,1045, 740,1057, 670,1055, 600,1045, 545,1025, 490,1000, 450,975, 420,950, 385,930, 355,905, 312,880, 290,845,
        250,808, 212,793, 162,768, 140,730, 120,690, 85,650, 70,612, 50,572, 38,520, 22,465, 8,405, 12,350, 30,300, 66,246, 120,213, 155,180,
        200,150, 245,125, 290,110, 340,102, 398,108, 422,76, 460,52, 520,38, 562,54);

    static readonly Vector2[] Sand = P(1035,992, 965,968, 975,915, 1010,865, 1065,840, 1130,822, 1200,810, 1262,795, 1318,812, 1326,872, 1240,916, 1130,934, 1080,972);
    // A sandy islet with palms, reached over a plank bridge.
    static readonly Vector2[] Islet = P(1262,972, 1290,958, 1326,960, 1352,980, 1356,1008, 1334,1032, 1296,1038, 1262,1022, 1250,996);
    // Decks on posts over the water: from, to, half the width, and height above the sea.
    static readonly (Vector2 a, Vector2 b, float half, float high)[] Decking = { (new(1240,884), new(1284,980), 6.5f, .78f), (new(928,1052), new(1008,1052), 11f, QuayHigh), (new(1008,1055), new(1066,1055), 9f, QuayHigh), (new(1010,1031), new(1066,1031), 15.5f, QuayHigh) }; // the little island, the head of the pier, and the fishing shop: terrace and floor
    static readonly Vector2[] Harbour = P(700,238, 748,238, 748,254, 700,254);

    // Closed = the first point is the last as well.
    static readonly Vector2[][] Roads =
    {
        // Few roads, as in a housing estate: streets that end between the houses, none that runs round them.
        P(645,500, 628,538, 606,576, 578,624),                                 // 0 from the square to the bridge of the farm
        // 1 The southern gate of the farm, over the bridge, and along the coast to the quay.
        P(372,664, 372,690, 374,722, 386,762, 400,802, 396,832, 378,860, 386,888, 410,914, 455,934, 520,948, 580,972, 632,982, 716,985, 800,980, 872,960, 930,922, 956,914),
        P(372,694, 340,692, 314,691, 268,692, 210,692, 172,688),               // 2 the seaside park
        P(480,590, 532,622, 578,624),                                          // 3 the farm's own bridge
        P(552,705, 640,704, 724,704, 800,704, 900,704, 1000,704, 1072,704),     // 4 the street of houses, straight to the eastern street
        P(724,597, 724,650, 724,704, 724,756, 723,806, 719,870, 716,944),      // 5 the main street: from the square to the sea
        P(723,806, 660,809, 580,809, 548,806),                                 // 6 second lane
        P(858,914, 860,936, 872,960),                                          // 7 the gate of the arena
        P(838,420, 890,432, 945,436, 1006,436, 1072,436, 1150,436, 1230,437, 1290,444, 1332,464), // 8 the market street: every shop on its north side
        P(945,330, 945,362, 945,400, 945,436),                                 // 9 the prayer house
        P(1072,436, 1070,402, 1068,358, 1092,318, 1126,300, 1164,296),         // 10 the library
        P(1332,464, 1360,498, 1350,540, 1338,572, 1356,622, 1346,680, 1338,722, 1318,762, 1268,776, 1210,800, 1150,806, 1090,800, 1030,826, 980,870, 956,920, 962,965), // 11 by the sea
        P(1072,626, 1150,628, 1240,628, 1300,626, 1352,622),                   // 12 the lane of the animals
        P(1072,436, 1072,520, 1072,612, 1072,704, 1074,756, 1090,800),         // 13 the eastern street: market, houses, beach
        P(1318,763, 1331,782, 1344,803),                                       // 14 down to the breakwater
    };

    // From a door to the road.
    static readonly Vector2[][] Doorways =
    {
        P(1156,272, 1158,292), P(1006,404, 1006,436), P(1124,404, 1124,436), P(1196,404, 1196,436), P(1268,404, 1268,440),
        P(899,578, 899,640, 899,702), P(946,668, 946,702), P(1018,668, 1018,702), P(1240,598, 1240,626), P(1150,592, 1150,604, 1150,626), P(1136,591, 1150,592, 1158,591),
        P(592,668, 592,698), P(664,668, 664,697), P(784,668, 784,698), P(852,668, 852,698), P(584,776, 584,803), P(660,776, 660,803),
    };

    static readonly Vector2 Square = new(724, 407);
    const float SquareRadius = 122f;

    static readonly Vector2[] River = P(536,490, 549,517, 551,546, 534,578, 508,608, 476,634, 452,664, 434,700, 406,736, 378,770, 345,802, 305,836, 262,868);
    const float RiverHalf = 13f;

    static readonly Vector2[] Field = P(505,727, 945,727, 958,790, 944,852, 904,902, 850,935, 780,948, 650,948, 582,930, 522,895, 482,850, 470,790);
    static readonly Vector2[] Farm = P(612,598, 868,598, 868,628, 935,650, 935,727, 560,727, 562,664, 602,628);
    static readonly Vector2[] Yard = P(790,545, 1025,545, 1045,615, 1050,730, 990,735, 935,650, 790,620);
    static readonly Vector2[] Hall = P(872,216, 1018,216, 1018,312, 872,312);

    // Garden beds: x, y, width, height.
    static readonly Rect[] Beds =
    {
        new(1202,252,66,40), new(1150,478,46,24), new(1204,478,46,24), new(1258,478,46,24),
        new(1150,509,46,24), new(1204,509,46,24), new(1258,509,46,24),
    };
    static readonly (Vector2 centre, Vector2 size, float turn)[] TurnedBeds = { };

    // The places one can walk into beside the roads, level for the buildings to come: centre and radius.
    static readonly Vector3[] Plots =
    {
        new(600,1009,26), new(853,536,20), new(1049,592,15), new(905,380,15), new(517,975,24), new(222,772,14), new(706,1030,15), // cosy corners
        new(586,312,32), new(582,384,18), new(592,650,34), new(664,650,34), new(784,650,34), new(852,650,34), new(584,758,34), new(660,758,34), new(858,852,74), new(650,868,18), new(780,740,24), new(824,740,24), new(868,740,24), new(910,740,22), new(204,728,30), new(306,772,26), new(962,560,26), new(1264,716,24), new(846,1008,22), // windmill, camp, playground, shelter, fish racks
        new(1158,242,42), new(1006,383,40), new(1124,383,36), new(1196,383,36), new(1268,383,36), // library, and the shops in a row
        new(946,650,34), new(1018,650,34), new(899,558,30), new(1150,584,42), new(1240,578,34), new(1172,680,68), new(1262,675,70),
    };

    // Stairs: from the top to the bottom, height above the sea there, width.
    static readonly (Vector2 top, Vector2 foot, float high, float low, float width)[] Stairs =
    {
        (new(724,288), new(724,250), 4.8f, 2.2f, 38f), (new(724,533), new(724,597), 4.8f, 3f, 38f), (new(945,300), new(945,326), 5.6f, -1f, 32f), (new(716,944), new(716,970), 3f, -1f, 36f),
        // Down to the pond (logs), and down to the stepping stones from the west (logs) and the east (stone).
        (new(504,531), new(523,520), -1f, ShoreDeck, 15f), (new(384,684), CrossWest, -1f, CrossHigh, 15f), (new(488,702), CrossEast, -1f, CrossHigh, 15f),
    };

    const int StoneStairs = 4; // the first ones, with walls on both sides

    // The main roads: their climbs have stone steps.
    static readonly int[] StoneRoads = { 5, 8, 13 }; // south and east from the square, and between market and beach
    static readonly int[] PavedRoads = { 0, 4, 5, 6, 8, 9, 10, 11, 12, 13 };

    // The land the roads climb over: centre and radius, and how many metres it lifts (or lowers) them.
    static readonly Vector3[] Hills =
    {
        new(480,190,105), new(955,80,100), new(180,380,115), new(330,500,75), new(230,640,95), new(390,850,85), new(560,960,75), new(880,965,80),
        new(1130,250,125), new(1300,410,95), new(1130,500,80), new(1300,650,115), new(1060,720,65), new(1010,890,60), new(270,225,110), new(592,322,72),
    };
    static readonly float[] HillHeights = { 4.4f, 4f, 6f, -2.4f, .6f, 4.4f, 2.6f, .2f, 7.2f, 1f, 0f, 2.2f, 2f, 1.6f, 4f, 1.2f };

    static readonly (Vector2 at, float turn, float length)[] Bridges = { (new(507,607), 32f, 64f), (new(386,762), 73f, 78f) };

    static List<Vector2> Curve(Vector2[] p, bool closed)
    {
        var line = new List<Vector2>();
        int count = closed ? p.Length : p.Length - 1;
        Vector2 At(int i) => closed ? p[(i + p.Length) % p.Length] : i < 0 ? p[0] * 2f - p[1] : i >= p.Length ? p[^1] * 2f - p[^2] : p[i];
        for (int i = 0; i < count; i++)
        {
            Vector2 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
            int steps = Mathf.Max(2, Mathf.CeilToInt((c - b).magnitude / 5f));
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                line.Add(.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
            }
        }
        if (!closed) line.Add(p[^1]);
        return line;
    }
}

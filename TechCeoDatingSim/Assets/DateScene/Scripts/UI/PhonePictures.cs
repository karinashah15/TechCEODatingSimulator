using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// The pictures in her phone, drawn on the spot (there are no photo files for them): simple,
    /// colourful illustrations of Rome (the Colosseum), Vienna (the big wheel), Istanbul (a mosque
    /// at sunset), Prague (the bridge tower), Palermo (the sea and the mountain), Lisbon (a yellow
    /// tram), Geneva (the lake fountain and the Alps), a swimming pool, and her parents.
    /// A photo in <see cref="PhoneContents"/> picks one by its Scene name; give it an Image instead
    /// to use a real picture.
    /// Each is a short list of shapes, coordinates from 0 to 1 (0,0 bottom left), colours 0 to 1:
    /// grad v0 v1 r g b r g b (a band from colour 1 at v0 to colour 2 at v1), rect x0 y0 x1 y1,
    /// circle x y radius, ellipse x y rx ry, ring x y radius width, tri x0 y0 x1 y1 x2 y2,
    /// poly n x0 y0 ... (n corners), arch x0 y0 x1 y1 (a round-topped doorway), line x0 y0 x1 y1 width;
    /// each followed by r g b. Later shapes are drawn over earlier ones.
    /// </summary>
    public static class PhonePictures
    {
        const int k_Size = 192;
        const int k_Samples = 2;   // per side, per pixel: smooths the edges

        /// <summary>The names a photo's Scene can be.</summary>
        public static IEnumerable<string> scenes => k_Pictures.Keys;

        static readonly Dictionary<string, string> k_Pictures = new Dictionary<string, string>
        {
            ["rome"] = @"
                grad 0.2 1 1 0.74 0.45 0.42 0.5 0.82
                circle 0.18 0.8 0.07 1 0.95 0.75
                rect 0 0 1 0.22 0.62 0.55 0.42
                poly 5 0.08 0.22 0.92 0.22 0.92 0.5 0.6 0.66 0.08 0.66 0.86 0.7 0.5
                rect 0.08 0.36 0.92 0.38 0.7 0.55 0.38
                rect 0.08 0.51 0.9 0.53 0.7 0.55 0.38
                arch 0.11 0.24 0.165 0.34 0.36 0.26 0.18
                arch 0.21 0.24 0.265 0.34 0.36 0.26 0.18
                arch 0.31 0.24 0.365 0.34 0.36 0.26 0.18
                arch 0.41 0.24 0.465 0.34 0.36 0.26 0.18
                arch 0.51 0.24 0.565 0.34 0.36 0.26 0.18
                arch 0.61 0.24 0.665 0.34 0.36 0.26 0.18
                arch 0.71 0.24 0.765 0.34 0.36 0.26 0.18
                arch 0.81 0.24 0.865 0.34 0.36 0.26 0.18
                arch 0.11 0.39 0.165 0.49 0.36 0.26 0.18
                arch 0.21 0.39 0.265 0.49 0.36 0.26 0.18
                arch 0.31 0.39 0.365 0.49 0.36 0.26 0.18
                arch 0.41 0.39 0.465 0.49 0.36 0.26 0.18
                arch 0.51 0.39 0.565 0.49 0.36 0.26 0.18
                arch 0.61 0.39 0.665 0.49 0.36 0.26 0.18
                arch 0.71 0.39 0.765 0.49 0.36 0.26 0.18
                arch 0.81 0.39 0.865 0.49 0.36 0.26 0.18
                arch 0.11 0.54 0.165 0.62 0.36 0.26 0.18
                arch 0.21 0.54 0.265 0.62 0.36 0.26 0.18
                arch 0.31 0.54 0.365 0.62 0.36 0.26 0.18
                arch 0.41 0.54 0.465 0.62 0.36 0.26 0.18
                arch 0.51 0.54 0.565 0.62 0.36 0.26 0.18",
            ["vienna"] = @"
                grad 0 1 0.78 0.9 1 0.35 0.6 0.92
                ellipse 0.18 0.86 0.1 0.04 1 1 1
                ellipse 0.27 0.88 0.07 0.035 1 1 1
                rect 0 0 1 0.15 0.45 0.66 0.35
                line 0.6 0.55 0.45 0.15 0.022 0.55 0.2 0.18
                line 0.6 0.55 0.75 0.15 0.022 0.55 0.2 0.18
                ring 0.6 0.55 0.32 0.016 0.55 0.2 0.18
                ring 0.6 0.55 0.27 0.008 0.55 0.2 0.18
                line 0.6 0.55 0.92 0.55 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.8771 0.71 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.76 0.8271 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.6 0.87 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.44 0.8271 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.3229 0.71 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.28 0.55 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.3229 0.39 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.44 0.2729 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.6 0.23 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.76 0.2729 0.005 0.55 0.2 0.18
                line 0.6 0.55 0.8771 0.39 0.005 0.55 0.2 0.18
                circle 0.6 0.55 0.03 0.4 0.15 0.12
                circle 0.9136 0.6136 0.026 0.85 0.16 0.16
                circle 0.8606 0.7356 0.026 0.85 0.16 0.16
                circle 0.7626 0.8256 0.026 0.85 0.16 0.16
                circle 0.6365 0.8679 0.026 0.85 0.16 0.16
                circle 0.504 0.8553 0.026 0.85 0.16 0.16
                circle 0.3881 0.7898 0.026 0.85 0.16 0.16
                circle 0.3089 0.6829 0.026 0.85 0.16 0.16
                circle 0.28 0.553 0.026 0.85 0.16 0.16
                circle 0.3064 0.4226 0.026 0.85 0.16 0.16
                circle 0.3836 0.3142 0.026 0.85 0.16 0.16
                circle 0.4982 0.2466 0.026 0.85 0.16 0.16
                circle 0.6304 0.2315 0.026 0.85 0.16 0.16
                circle 0.7574 0.2714 0.026 0.85 0.16 0.16
                circle 0.8571 0.3595 0.026 0.85 0.16 0.16
                circle 0.9124 0.4805 0.026 0.85 0.16 0.16
                circle 0.08 0.16 0.07 0.25 0.45 0.22
                circle 0.2 0.16 0.07 0.25 0.45 0.22
                circle 0.9 0.16 0.07 0.25 0.45 0.22",
            ["istanbul"] = @"
                grad 0.28 1 1 0.62 0.4 0.38 0.28 0.58
                circle 0.85 0.5 0.06 1 0.86 0.6
                rect 0 0 1 0.28 0.25 0.32 0.5
                rect 0.1 0.2 0.9 0.21 0.9 0.6 0.45
                rect 0.2 0.14 0.8 0.15 0.85 0.55 0.45
                rect 0.2 0.28 0.8 0.42 0.18 0.12 0.2
                ellipse 0.5 0.42 0.17 0.14 0.18 0.12 0.2
                ellipse 0.33 0.42 0.09 0.07 0.18 0.12 0.2
                ellipse 0.67 0.42 0.09 0.07 0.18 0.12 0.2
                ellipse 0.25 0.44 0.04 0.035 0.18 0.12 0.2
                ellipse 0.75 0.44 0.04 0.035 0.18 0.12 0.2
                line 0.5 0.55 0.5 0.62 0.007 0.18 0.12 0.2
                rect 0.12 0.28 0.14 0.7 0.18 0.12 0.2
                tri 0.117 0.7 0.143 0.7 0.13 0.78 0.18 0.12 0.2
                rect 0.112 0.6 0.148 0.61 0.18 0.12 0.2
                rect 0.22 0.28 0.235 0.62 0.18 0.12 0.2
                tri 0.217 0.62 0.238 0.62 0.2275 0.7 0.18 0.12 0.2
                rect 0.212 0.52 0.243 0.53 0.18 0.12 0.2
                rect 0.765 0.28 0.78 0.62 0.18 0.12 0.2
                tri 0.762 0.62 0.783 0.62 0.7725 0.7 0.18 0.12 0.2
                rect 0.757 0.52 0.788 0.53 0.18 0.12 0.2
                rect 0.86 0.28 0.88 0.7 0.18 0.12 0.2
                tri 0.857 0.7 0.883 0.7 0.87 0.78 0.18 0.12 0.2
                rect 0.852 0.6 0.888 0.61 0.18 0.12 0.2",
            ["prague"] = @"
                grad 0.3 1 0.95 0.86 0.78 0.55 0.7 0.88
                poly 6 0 0.42 0.25 0.55 0.6 0.5 1 0.45 1 0.35 0 0.35 0.55 0.6 0.58
                rect 0.32 0.5 0.52 0.58 0.45 0.47 0.5
                tri 0.4 0.58 0.44 0.58 0.42 0.7 0.45 0.47 0.5
                rect 0.55 0.48 0.62 0.54 0.45 0.47 0.5
                rect 0 0 1 0.3 0.35 0.5 0.6
                rect 0 0.18 1 0.36 0.5 0.42 0.35
                arch 0.02 0.18 0.16 0.3 0.35 0.5 0.6
                arch 0.22 0.18 0.36 0.3 0.35 0.5 0.6
                arch 0.42 0.18 0.56 0.3 0.35 0.5 0.6
                arch 0.62 0.18 0.76 0.3 0.35 0.5 0.6
                arch 0.82 0.18 0.96 0.3 0.35 0.5 0.6
                rect 0.35 0.36 0.37 0.44 0.25 0.22 0.2
                rect 0.5 0.36 0.52 0.44 0.25 0.22 0.2
                rect 0.65 0.36 0.67 0.44 0.25 0.22 0.2
                rect 0.8 0.36 0.82 0.44 0.25 0.22 0.2
                rect 0.06 0.36 0.24 0.7 0.32 0.28 0.26
                tri 0.04 0.7 0.26 0.7 0.15 0.9 0.2 0.2 0.22
                arch 0.11 0.36 0.19 0.48 0.15 0.12 0.1
                rect 0.1 0.56 0.13 0.62 0.15 0.12 0.1
                rect 0.17 0.56 0.2 0.62 0.15 0.12 0.1",
            ["palermo"] = @"
                grad 0.3 1 0.85 0.93 1 0.4 0.7 0.95
                poly 4 0.35 0.3 0.55 0.62 0.68 0.58 0.95 0.3 0.56 0.6 0.46
                rect 0 0 1 0.32 0.15 0.6 0.7
                rect 0 0.28 1 0.32 0.4 0.76 0.8
                tri 0.76 0.33 0.8 0.33 0.79 0.42 1 1 1
                rect 0.75 0.31 0.82 0.33 0.6 0.35 0.25
                poly 4 0 0 1 0 1 0.08 0 0.14 0.93 0.85 0.65
                line 0.2 0.1 0.23 0.4 0.026 0.5 0.35 0.22
                line 0.23 0.4 0.21 0.65 0.02 0.5 0.35 0.22
                tri 0.21 0.67 0.22 0.63 0.04 0.58 0.2 0.52 0.25
                tri 0.21 0.67 0.22 0.63 0.08 0.74 0.2 0.52 0.25
                tri 0.21 0.67 0.22 0.63 0.22 0.84 0.2 0.52 0.25
                tri 0.21 0.67 0.22 0.63 0.36 0.76 0.2 0.52 0.25
                tri 0.21 0.67 0.22 0.63 0.4 0.6 0.2 0.52 0.25
                tri 0.21 0.67 0.22 0.63 0.3 0.52 0.2 0.52 0.25
                tri 0.21 0.67 0.22 0.63 0.12 0.52 0.2 0.52 0.25",
            ["lisbon"] = @"
                grad 0.2 1 0.82 0.91 1 0.45 0.7 0.95
                rect 0 0.2 0.22 0.55 0.96 0.8 0.6
                tri -0.01 0.55 0.23 0.55 0.11 0.63 0.76 0.36 0.2
                rect 0.0484 0.45 0.0934 0.5 0.3 0.32 0.38
                rect 0.1364 0.45 0.1814 0.5 0.3 0.32 0.38
                rect 0.22 0.2 0.42 0.62 0.6 0.76 0.86
                tri 0.21 0.62 0.43 0.62 0.32 0.7 0.76 0.36 0.2
                rect 0.264 0.45 0.309 0.5 0.3 0.32 0.38
                rect 0.344 0.45 0.389 0.5 0.3 0.32 0.38
                rect 0.264 0.54 0.309 0.59 0.3 0.32 0.38
                rect 0.344 0.54 0.389 0.59 0.3 0.32 0.38
                rect 0.42 0.2 0.6 0.5 0.95 0.66 0.6
                tri 0.41 0.5 0.61 0.5 0.51 0.58 0.76 0.36 0.2
                rect 0.6 0.2 0.8 0.66 0.92 0.9 0.74
                tri 0.59 0.66 0.81 0.66 0.7 0.74 0.76 0.36 0.2
                rect 0.644 0.45 0.689 0.5 0.3 0.32 0.38
                rect 0.724 0.45 0.769 0.5 0.3 0.32 0.38
                rect 0.644 0.54 0.689 0.59 0.3 0.32 0.38
                rect 0.724 0.54 0.769 0.59 0.3 0.32 0.38
                rect 0.8 0.2 1 0.58 0.7 0.86 0.7
                tri 0.79 0.58 1.01 0.58 0.9 0.66 0.76 0.36 0.2
                rect 0.844 0.45 0.889 0.5 0.3 0.32 0.38
                rect 0.924 0.45 0.969 0.5 0.3 0.32 0.38
                rect 0 0 1 0.2 0.56 0.54 0.5
                rect 0 0.06 1 0.07 0.35 0.35 0.35
                rect 0 0.02 1 0.03 0.35 0.35 0.35
                rect 0.25 0.12 0.75 0.38 0.98 0.8 0.1
                rect 0.27 0.38 0.73 0.41 0.9 0.9 0.85
                rect 0.25 0.12 0.75 0.16 0.85 0.64 0.1
                line 0.5 0.41 0.6 0.56 0.006 0.25 0.25 0.25
                rect 0.29 0.26 0.36 0.34 0.75 0.88 0.95
                rect 0.39 0.26 0.46 0.34 0.75 0.88 0.95
                rect 0.49 0.26 0.56 0.34 0.75 0.88 0.95
                rect 0.59 0.26 0.66 0.34 0.75 0.88 0.95
                rect 0.65 0.26 0.71 0.34 0.75 0.88 0.95
                circle 0.34 0.12 0.032 0.15 0.15 0.15
                circle 0.66 0.12 0.032 0.15 0.15 0.15",
            ["geneva"] = @"
                grad 0.34 1 0.88 0.93 1 0.45 0.68 0.95
                poly 9 0 0.4 0.15 0.58 0.3 0.45 0.45 0.66 0.62 0.48 0.8 0.62 1 0.45 1 0.35 0 0.35 0.6 0.65 0.76
                tri 0.11 0.53 0.19 0.53 0.15 0.58 0.98 0.99 1
                tri 0.4 0.6 0.5 0.6 0.45 0.66 0.98 0.99 1
                tri 0.75 0.56 0.85 0.56 0.8 0.62 0.98 0.99 1
                rect 0 0.33 1 0.37 0.45 0.56 0.45
                rect 0 0 1 0.34 0.3 0.55 0.8
                rect 0.05 0.2 0.35 0.205 0.55 0.75 0.92
                rect 0.45 0.12 0.9 0.125 0.55 0.75 0.92
                rect 0.55 0.3 0.78 0.32 0.6 0.6 0.62
                tri 0.655 0.32 0.685 0.32 0.67 0.86 0.98 0.99 1
                ellipse 0.668 0.83 0.035 0.06 0.93 0.96 1
                ellipse 0.7 0.76 0.03 0.05 0.93 0.96 1
                ellipse 0.72 0.7 0.022 0.035 0.93 0.96 1",
            ["pool"] = @"
                rect 0 0 1 1 0.25 0.66 0.86
                line 0 0.08 1 0.08 0.006 0.5 0.82 0.96
                line 0 0.19 1 0.2297 0.006 0.5 0.82 0.96
                line 0 0.3 1 0.2898 0.006 0.5 0.82 0.96
                line 0 0.41 1 0.373 0.006 0.5 0.82 0.96
                line 0 0.52 1 0.5398 0.006 0.5 0.82 0.96
                line 0 0.63 1 0.6619 0.006 0.5 0.82 0.96
                line 0 0.74 1 0.712 0.006 0.5 0.82 0.96
                line 0 0.85 1 0.8253 0.006 0.5 0.82 0.96
                line 0 0.96 1 0.9944 0.006 0.5 0.82 0.96
                rect 0.1 0.363 0.9 0.387 0.13 0.42 0.68
                rect 0.1 0.325 0.12 0.425 0.13 0.42 0.68
                rect 0.88 0.325 0.9 0.425 0.13 0.42 0.68
                rect 0.1 0.613 0.9 0.637 0.13 0.42 0.68
                rect 0.1 0.575 0.12 0.675 0.13 0.42 0.68
                rect 0.88 0.575 0.9 0.675 0.13 0.42 0.68
                rect 0 0.236 0.045 0.264 0.92 0.18 0.18
                rect 0.05 0.236 0.095 0.264 1 1 1
                rect 0.1 0.236 0.145 0.264 0.92 0.18 0.18
                rect 0.15 0.236 0.195 0.264 1 1 1
                rect 0.2 0.236 0.245 0.264 0.92 0.18 0.18
                rect 0.25 0.236 0.295 0.264 1 1 1
                rect 0.3 0.236 0.345 0.264 0.92 0.18 0.18
                rect 0.35 0.236 0.395 0.264 1 1 1
                rect 0.4 0.236 0.445 0.264 0.92 0.18 0.18
                rect 0.45 0.236 0.495 0.264 1 1 1
                rect 0.5 0.236 0.545 0.264 0.92 0.18 0.18
                rect 0.55 0.236 0.595 0.264 1 1 1
                rect 0.6 0.236 0.645 0.264 0.92 0.18 0.18
                rect 0.65 0.236 0.695 0.264 1 1 1
                rect 0.7 0.236 0.745 0.264 0.92 0.18 0.18
                rect 0.75 0.236 0.795 0.264 1 1 1
                rect 0.8 0.236 0.845 0.264 0.92 0.18 0.18
                rect 0.85 0.236 0.895 0.264 1 1 1
                rect 0.9 0.236 0.945 0.264 0.92 0.18 0.18
                rect 0.95 0.236 0.995 0.264 1 1 1
                rect 0 0.486 0.045 0.514 0.92 0.18 0.18
                rect 0.05 0.486 0.095 0.514 1 1 1
                rect 0.1 0.486 0.145 0.514 0.92 0.18 0.18
                rect 0.15 0.486 0.195 0.514 1 1 1
                rect 0.2 0.486 0.245 0.514 0.92 0.18 0.18
                rect 0.25 0.486 0.295 0.514 1 1 1
                rect 0.3 0.486 0.345 0.514 0.92 0.18 0.18
                rect 0.35 0.486 0.395 0.514 1 1 1
                rect 0.4 0.486 0.445 0.514 0.92 0.18 0.18
                rect 0.45 0.486 0.495 0.514 1 1 1
                rect 0.5 0.486 0.545 0.514 0.92 0.18 0.18
                rect 0.55 0.486 0.595 0.514 1 1 1
                rect 0.6 0.486 0.645 0.514 0.92 0.18 0.18
                rect 0.65 0.486 0.695 0.514 1 1 1
                rect 0.7 0.486 0.745 0.514 0.92 0.18 0.18
                rect 0.75 0.486 0.795 0.514 1 1 1
                rect 0.8 0.486 0.845 0.514 0.92 0.18 0.18
                rect 0.85 0.486 0.895 0.514 1 1 1
                rect 0.9 0.486 0.945 0.514 0.92 0.18 0.18
                rect 0.95 0.486 0.995 0.514 1 1 1
                rect 0 0.736 0.045 0.764 0.92 0.18 0.18
                rect 0.05 0.736 0.095 0.764 1 1 1
                rect 0.1 0.736 0.145 0.764 0.92 0.18 0.18
                rect 0.15 0.736 0.195 0.764 1 1 1
                rect 0.2 0.736 0.245 0.764 0.92 0.18 0.18
                rect 0.25 0.736 0.295 0.764 1 1 1
                rect 0.3 0.736 0.345 0.764 0.92 0.18 0.18
                rect 0.35 0.736 0.395 0.764 1 1 1
                rect 0.4 0.736 0.445 0.764 0.92 0.18 0.18
                rect 0.45 0.736 0.495 0.764 1 1 1
                rect 0.5 0.736 0.545 0.764 0.92 0.18 0.18
                rect 0.55 0.736 0.595 0.764 1 1 1
                rect 0.6 0.736 0.645 0.764 0.92 0.18 0.18
                rect 0.65 0.736 0.695 0.764 1 1 1
                rect 0.7 0.736 0.745 0.764 0.92 0.18 0.18
                rect 0.75 0.736 0.795 0.764 1 1 1
                rect 0.8 0.736 0.845 0.764 0.92 0.18 0.18
                rect 0.85 0.736 0.895 0.764 1 1 1
                rect 0.9 0.736 0.945 0.764 0.92 0.18 0.18
                rect 0.95 0.736 0.995 0.764 1 1 1",
            ["parents"] = @"
                grad 0 1 0.95 0.88 0.78 0.85 0.74 0.64
                rect 0.06 0.55 0.32 0.92 0.98 0.96 0.9
                rect 0.08 0.57 0.3 0.9 0.78 0.88 0.98
                ellipse 0.34 0.1 0.2 0.24 0.25 0.3 0.45
                rect 0.31 0.3 0.37 0.38 0.95 0.8 0.68
                circle 0.34 0.5 0.12 0.95 0.8 0.68
                ellipse 0.34 0.6 0.12 0.05 0.6 0.6 0.62
                circle 0.3 0.52 0.012 0.2 0.15 0.15
                circle 0.38 0.52 0.012 0.2 0.15 0.15
                ellipse 0.34 0.45 0.04 0.016 0.2 0.15 0.15
                ellipse 0.34 0.458 0.04 0.014 0.95 0.8 0.68
                ellipse 0.66 0.08 0.19 0.22 0.65 0.25 0.35
                ellipse 0.66 0.47 0.135 0.14 0.45 0.3 0.2
                rect 0.63 0.28 0.69 0.36 0.95 0.8 0.68
                circle 0.66 0.47 0.11 0.95 0.8 0.68
                ellipse 0.66 0.56 0.11 0.045 0.45 0.3 0.2
                circle 0.62 0.49 0.011 0.2 0.15 0.15
                circle 0.7 0.49 0.011 0.2 0.15 0.15
                ellipse 0.66 0.42 0.036 0.015 0.2 0.15 0.15
                ellipse 0.66 0.428 0.036 0.013 0.95 0.8 0.68",
        };

        /// <summary>Draws the picture called <paramref name="scene"/>, or returns null if there's no such picture.</summary>
        public static Texture2D Draw(string scene)
        {
            if (string.IsNullOrWhiteSpace(scene) || !k_Pictures.TryGetValue(scene.Trim().ToLowerInvariant(), out var script))
                return null;
            int n = k_Size * k_Samples;
            var buffer = new Color[n * n];
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = Color.white;
            foreach (var raw in script.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0)
                    continue;
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var a = new float[parts.Length - 1];
                for (int i = 1; i < parts.Length; i++)
                    a[i - 1] = float.Parse(parts[i], CultureInfo.InvariantCulture);
                Paint(buffer, n, parts[0], a);
            }
            var pixels = new Color[k_Size * k_Size];
            float share = 1f / (k_Samples * k_Samples);
            for (int y = 0; y < k_Size; y++)
            for (int x = 0; x < k_Size; x++)
            {
                var sum = Color.clear;
                for (int dy = 0; dy < k_Samples; dy++)
                for (int dx = 0; dx < k_Samples; dx++)
                    sum += buffer[(y * k_Samples + dy) * n + x * k_Samples + dx];
                var c = sum * share;
                c.a = 1f;
                pixels[y * k_Size + x] = c;
            }
            var texture = new Texture2D(k_Size, k_Size, TextureFormat.RGBA32, false)
            {
                name = $"Phone Picture ({scene})",
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static void Paint(Color[] buffer, int n, string shape, float[] a)
        {
            var colour = new Color(a[a.Length - 3], a[a.Length - 2], a[a.Length - 1], 1f);
            if (shape == "grad")
            {
                var top = colour;
                var bottom = new Color(a[2], a[3], a[4], 1f);
                for (int y = 0; y < n; y++)
                {
                    float v = (y + 0.5f) / n;
                    if (v < a[0] || v > a[1])
                        continue;
                    var c = Color.Lerp(bottom, top, (v - a[0]) / Mathf.Max(1e-6f, a[1] - a[0]));
                    for (int x = 0; x < n; x++)
                        buffer[y * n + x] = c;
                }
                return;
            }
            Bounds(shape, a, out float u0, out float v0, out float u1, out float v1);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(u0 * n)), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(u1 * n));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(v0 * n)), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(v1 * n));
            for (int y = y0; y <= y1; y++)
            {
                float v = (y + 0.5f) / n;
                for (int x = x0; x <= x1; x++)
                    if (Inside(shape, a, (x + 0.5f) / n, v))
                        buffer[y * n + x] = colour;
            }
        }

        // a box around the shape, so only the pixels near it are tested
        static void Bounds(string shape, float[] a, out float u0, out float v0, out float u1, out float v1)
        {
            switch (shape)
            {
                case "circle": u0 = a[0] - a[2]; u1 = a[0] + a[2]; v0 = a[1] - a[2]; v1 = a[1] + a[2]; return;
                case "ellipse": u0 = a[0] - a[2]; u1 = a[0] + a[2]; v0 = a[1] - a[3]; v1 = a[1] + a[3]; return;
                case "ring": u0 = a[0] - a[2] - a[3]; u1 = a[0] + a[2] + a[3]; v0 = a[1] - a[2] - a[3]; v1 = a[1] + a[2] + a[3]; return;
                case "line":
                    u0 = Mathf.Min(a[0], a[2]) - a[4]; u1 = Mathf.Max(a[0], a[2]) + a[4];
                    v0 = Mathf.Min(a[1], a[3]) - a[4]; v1 = Mathf.Max(a[1], a[3]) + a[4]; return;
                case "tri":
                    u0 = Mathf.Min(a[0], Mathf.Min(a[2], a[4])); u1 = Mathf.Max(a[0], Mathf.Max(a[2], a[4]));
                    v0 = Mathf.Min(a[1], Mathf.Min(a[3], a[5])); v1 = Mathf.Max(a[1], Mathf.Max(a[3], a[5])); return;
                case "poly":
                    u0 = v0 = float.MaxValue; u1 = v1 = float.MinValue;
                    for (int i = 0; i < (int)a[0]; i++)
                    {
                        u0 = Mathf.Min(u0, a[1 + 2 * i]); u1 = Mathf.Max(u1, a[1 + 2 * i]);
                        v0 = Mathf.Min(v0, a[2 + 2 * i]); v1 = Mathf.Max(v1, a[2 + 2 * i]);
                    }
                    return;
                default: u0 = a[0]; v0 = a[1]; u1 = a[2]; v1 = a[3]; return;   // rect, arch
            }
        }

        static bool Inside(string shape, float[] a, float u, float v)
        {
            switch (shape)
            {
                case "rect": return u >= a[0] && u <= a[2] && v >= a[1] && v <= a[3];
                case "circle": return (u - a[0]) * (u - a[0]) + (v - a[1]) * (v - a[1]) <= a[2] * a[2];
                case "ellipse":
                {
                    float du = (u - a[0]) / a[2], dv = (v - a[1]) / a[3];
                    return du * du + dv * dv <= 1f;
                }
                case "ring":
                    return Mathf.Abs(Mathf.Sqrt((u - a[0]) * (u - a[0]) + (v - a[1]) * (v - a[1])) - a[2]) <= a[3] * 0.5f;
                case "arch":
                {
                    float r = (a[2] - a[0]) * 0.5f;
                    if (u >= a[0] && u <= a[2] && v >= a[1] && v <= a[3] - r)
                        return true;
                    float du = u - (a[0] + r), dv = v - (a[3] - r);
                    return du * du + dv * dv <= r * r;
                }
                case "line":
                {
                    float dx = a[2] - a[0], dy = a[3] - a[1], len2 = dx * dx + dy * dy;
                    float t = len2 <= 0f ? 0f : Mathf.Clamp01(((u - a[0]) * dx + (v - a[1]) * dy) / len2);
                    float px = a[0] + t * dx - u, py = a[1] + t * dy - v;
                    return px * px + py * py <= a[4] * a[4] * 0.25f;
                }
                case "tri":
                    return InPolygon(u, v, a, 0, 3);
                case "poly":
                    return InPolygon(u, v, a, 1, (int)a[0]);
                default:
                    return false;
            }
        }

        static bool InPolygon(float u, float v, float[] a, int start, int count)
        {
            bool inside = false;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float xi = a[start + 2 * i], yi = a[start + 2 * i + 1];
                float xj = a[start + 2 * j], yj = a[start + 2 * j + 1];
                if ((yi > v) != (yj > v) && u < (xj - xi) * (v - yi) / (yj - yi) + xi)
                    inside = !inside;
            }
            return inside;
        }
    }
}

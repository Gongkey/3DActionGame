using System;
using UnityEngine;

namespace NeonArcade
{
    // One numeric texture and property block per cube, shared across its six faces.
    internal sealed class DestroyBlocksBlockNumber : IDisposable
    {
        // Each row is a five-bit scanline of a digit, from top to bottom.
        static readonly byte[,] Digits = {
            { 14, 17, 19, 21, 25, 17, 14 }, { 4, 12, 4, 4, 4, 4, 14 },
            { 14, 17, 1, 2, 4, 8, 31 }, { 30, 1, 1, 14, 1, 1, 30 },
            { 2, 6, 10, 18, 31, 2, 2 }, { 31, 16, 16, 30, 1, 1, 30 },
            { 14, 16, 16, 30, 17, 17, 14 }, { 31, 1, 2, 4, 8, 8, 8 },
            { 14, 17, 17, 14, 17, 17, 14 }, { 14, 17, 17, 15, 1, 1, 14 }
        };

        const int TextureSide = 80;

        readonly MeshRenderer mesh;
        readonly Texture2D numeral;
        readonly byte[] ink = new byte[TextureSide * TextureSide];
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        float glowUntil = -1f;
        bool redNumeral;

        public int Remaining { get; private set; }
        public bool IsOvercharged => Time.time < glowUntil;

        public DestroyBlocksBlockNumber(MeshRenderer mesh, float side, int initial)
        {
            this.mesh = mesh;
            Remaining = initial;
            numeral = new Texture2D(TextureSide, TextureSide, TextureFormat.R8, true, true)
            {
                name = "DestroyBlocks block number",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 4
            };
            DrawNumber();
            properties.SetTexture("_LabelTex", numeral);
            properties.SetFloat("_LabelOpacity", 1);
            properties.SetFloat("_LabelCellSize", side + .025f);
            mesh.SetPropertyBlock(properties);
        }

        public void ApplyHit(bool matches, int power, DestroyBlocksDifficulty difficulty)
        {
            if (!matches && difficulty == DestroyBlocksDifficulty.Easy) return;
            if (!matches && difficulty == DestroyBlocksDifficulty.Normal) power = power / 2 + power % 2;
            Remaining = matches ? Mathf.Max(0, Remaining - power) : (int)Math.Min(int.MaxValue, (long)Remaining + power);
            if (Remaining > 0) DrawNumber();
            if (!matches)
            {
                glowUntil = Time.time + DestroyBlocksEffects.MismatchDuration;
                SetRedNumeral(true);
            }
        }

        internal void SetRimTransition(Color incoming, float progress)
        {
            properties.SetColor("_IncomingRimColor", incoming);
            properties.SetFloat("_RimTransition", progress);
            mesh.SetPropertyBlock(properties);
        }

        internal void SetSide(float side)
        {
            properties.SetFloat("_LabelCellSize",side + .025f);
            mesh.SetPropertyBlock(properties);
        }

        public void Refresh()
        {
            if (redNumeral && !IsOvercharged) SetRedNumeral(false);
        }

        void SetRedNumeral(bool red)
        {
            if (redNumeral == red) return;
            redNumeral = red;
            properties.SetFloat("_NumberOverload", red ? 1 : 0);
            mesh.SetPropertyBlock(properties);
        }

        void DrawNumber()
        {
            Array.Clear(ink, 0, ink.Length);
            int count = 1;
            for (int n = Remaining; n >= 10; n /= 10) count++;
            int width = count * 6 - 1;
            int scale = Mathf.Min(6, (TextureSide - 12) / width);
            int x = (TextureSide - width * scale) / 2 + (count - 1) * 6 * scale;
            int bottom = (TextureSide - 7 * scale) / 2;
            int value = Remaining;
            for (int digit = 0; digit < count; digit++, value /= 10, x -= 6 * scale)
            {
                for (int y = 0; y < 7; y++)
                {
                    int row = Digits[value % 10, 6 - y];
                    for (int column = 0; column < 5; column++)
                    {
                        if ((row & (16 >> column)) == 0) continue;
                        for (int dy = 0; dy < scale; dy++)
                        {
                            int pixel = (bottom + y * scale + dy) * TextureSide + x + column * scale;
                            for (int dx = 0; dx < scale; dx++) ink[pixel + dx] = 255;
                        }
                    }
                }
            }
            numeral.SetPixelData(ink, 0);
            numeral.Apply();
        }

        public void Dispose() => UnityEngine.Object.Destroy(numeral);
    }
}

using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Eulerian film step, once per <c>Step</c> call: spray, drying, advection by shear and gravity, beading (contract film).</summary>
public sealed partial class WindscreenDrops
{
    private bool[] _beadCandidate = Array.Empty<bool>();
    private const float FilmStepSeconds = 1f / 60f;
    private const float DryingRainLimitMmPerH = .01f;
    /// <summary>Per-component speed cap of the film advection, in cells per film step (contract film, 2026-11-29).</summary>
    private const float FilmSpeedCellsPerStep = .25f;

    private void InitializeFilmFlow()
    {
        int nx = _film.CellsX, ny = _film.CellsY;
        float dx = _width / nx, dy = _height / ny;
        float[] fx = _film.FlowX, fy = _film.FlowY;
        _beadCandidate = new bool[nx * ny];
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                Vector2 m = _airflow.Sample((i + .5f) * dx, (j + .5f) * dy);
                fx[j * nx + i] = m.X;
                fy[j * nx + i] = m.Y;
            }
    }

    /// <summary>Only the excess present at the start of the call may bead; the rest beads at the next call (contract film).</summary>
    private void MarkBeadCandidates()
    {
        float[] c = _film.Cells;
        float hBead = _specs.BeadUpThicknessMeters;
        for (int k = 0; k < c.Length; k++) _beadCandidate[k] = c[k] > hBead;
    }

    private void StepFilm(float dt, float rain, in Vector3 air, float spray)
    {
        int nf = Math.Max(1, (int)MathF.Ceiling(dt / FilmStepSeconds));
        float hf = dt / nf;
        float atX = -air.Y, atY = -air.X * _cosTheta + air.Z * _sinTheta;
        bool drying = rain < DryingRainLimitMmPerH && spray <= 0f;
        for (int f = 0; f < nf; f++)
        {
            if (spray > 0f) AddSpray(hf, spray / 1000f);
            if (drying) Dry(hf);
            FilmVelocities(atX, atY, hf);
            Advect(hf);
            Bead();
        }
    }

    /// <summary>Spray: deposit q·h over the glass, more at the top (weight 2(1 − η)).</summary>
    private void AddSpray(float h, float q)
    {
        float[] c = _film.Cells;
        int nx = _film.CellsX, ny = _film.CellsY;
        for (int j = 0; j < ny; j++)
        {
            float w = q * h * 2f * (1f - (j + .5f) / ny);
            int row = j * nx;
            for (int i = 0; i < nx; i++) c[row + i] += w;
        }
    }

    /// <summary>Drying without rain or spray: h *= exp(−h / DryingSeconds); the water removed is counted.</summary>
    private void Dry(float h)
    {
        float k = MathF.Exp(-h / _specs.DryingSeconds);
        float[] c = _film.Cells;
        double lost = 0;
        for (int i = 0; i < c.Length; i++) { lost += c[i] * (1f - k); c[i] *= k; }
        DryingLostVolume += lost * _film.CellArea;
    }

    /// <summary>
    /// Cell velocities u = h·τ/(2μ) + ρ g_t h²/(3μ) (m/s), each component capped at 0,25 cell per film step
    /// so that one advection sub-step never moves more than a quarter of a cell's content.
    /// </summary>
    private void FilmVelocities(float atX, float atY, float hf)
    {
        float[] c = _film.Cells, vx = _film.VelocityX, vy = _film.VelocityY;
        float bl = _specs.BoundaryLayerFactor;
        float tauK = .5f * WindscreenDropPhysics.AirDensity * WindscreenDropPhysics.SkinFriction;
        float wetK = 1f / (2f * WindscreenDropPhysics.WaterViscosity);
        float gx = WindscreenDropPhysics.WaterDensity * _apparentGravity.X / (3f * WindscreenDropPhysics.WaterViscosity);
        float gy = WindscreenDropPhysics.WaterDensity * _apparentGravity.Y / (3f * WindscreenDropPhysics.WaterViscosity);
        bool windy = atX != 0f || atY != 0f;
        float[] fx = _film.FlowX, fy = _film.FlowY;
        float capX = FilmSpeedCellsPerStep * _width / _film.CellsX / hf;
        float capY = FilmSpeedCellsPerStep * _height / _film.CellsY / hf;
        for (int k = 0; k < c.Length; k++)
        {
            float h = c[k];
            if (!(h > 0f)) { vx[k] = 0f; vy[k] = 0f; continue; }
            float ux = 0f, uy = 0f;
            if (windy)
            {
                float unx = bl * (atX + fx[k] * atY), uny = bl * (fy[k] * atY);
                float s = MathF.Sqrt(unx * unx + uny * uny);
                ux = h * tauK * s * unx * wetK;
                uy = h * tauK * s * uny * wetK;
            }
            ux = Math.Clamp(ux + gx * h * h, -capX, capX);
            uy = Math.Clamp(uy + gy * h * h, -capY, capY);
            vx[k] = ux; vy[k] = uy;
        }
    }

    /// <summary>Upwind advection over the faces, one sub-step per film step, from the start state; the edges only let water out.
    /// With the speed cap, the four outflows of a cell never exceed its content: no water is created or discarded.</summary>
    private void Advect(float hf)
    {
        float[] c = _film.Cells, next = _film.Next, vx = _film.VelocityX, vy = _film.VelocityY;
        int nx = _film.CellsX, ny = _film.CellsY;
        float dx = _width / nx, dy = _height / ny;
        float cellArea = _film.CellArea;
        Array.Copy(c, next, c.Length);

        float ax = hf / dx;
        for (int j = 0; j < ny; j++)
        {
            int row = j * nx;
            for (int f = 0; f <= nx; f++)
            {
                int left = f > 0 ? row + f - 1 : -1, right = f < nx ? row + f : -1;
                float uf = .5f * ((left >= 0 ? vx[left] : vx[right]) + (right >= 0 ? vx[right] : vx[left]));
                if (uf == 0f) continue;
                int from = uf > 0f ? left : right, to = uf > 0f ? right : left;
                if (from < 0) continue;
                MoveFlux(next, c[from] * MathF.Abs(uf) * ax, from, to, cellArea);
            }
        }

        float ay = hf / dy;
        for (int f = 0; f <= ny; f++)
        {
            for (int i = 0; i < nx; i++)
            {
                int down = f > 0 ? (f - 1) * nx + i : -1, up = f < ny ? f * nx + i : -1;
                float uf = .5f * ((down >= 0 ? vy[down] : vy[up]) + (up >= 0 ? vy[up] : vy[down]));
                if (uf == 0f) continue;
                int from = uf > 0f ? down : up, to = uf > 0f ? up : down;
                if (from < 0) continue;
                MoveFlux(next, c[from] * MathF.Abs(uf) * ay, from, to, cellArea);
            }
        }
        Array.Copy(next, c, c.Length);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private void MoveFlux(float[] next, float flux, int from, int to, float cellArea)
    {
        next[from] -= flux;
        if (to >= 0) next[to] += flux;
        else EdgeLostVolume += flux * cellArea;
    }

    /// <summary>Beading: a film thicker than BeadUpThicknessMeters breaks into a pinned drop at the cell centre.</summary>
    private void Bead()
    {
        float[] c = _film.Cells;
        int nx = _film.CellsX, ny = _film.CellsY;
        float dx = _width / nx, dy = _height / ny;
        float hBead = _specs.BeadUpThicknessMeters;
        for (int k = 0; k < c.Length && _count < _x.Length; k++)
        {
            if (!_beadCandidate[k] || !(c[k] > hBead)) continue;
            Vector2 centre = new((k % nx + .5f) * dx, (k / nx + .5f) * dy);
            if (Add(centre, (c[k] - hBead) * _film.CellArea) < 0) break;
            c[k] = hBead;
        }
    }
}

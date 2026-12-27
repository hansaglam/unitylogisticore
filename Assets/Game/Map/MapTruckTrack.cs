using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The way a truck takes along a drawn road: the road with its bends evened out over a stretch to each side, nearest
    /// points counting most. The roads come from real geography and kink every few screen points; a truck many kinks long
    /// can't follow them. Its way passes over them in one smooth curve, starts and ends exactly where the road does, and
    /// bends as evenly as the stretch is long. Pure maths on sums made once per road (<see cref="Lay"/>); a look-up
    /// (<see cref="At"/>) allocates nothing.
    /// </summary>
    public sealed class MapTruckTrack
    {
        readonly double[] _at;
        readonly double[] _x;
        readonly double[] _y;
        // The road summed up along itself once and twice: any weighted middle of it is then three look-ups.
        readonly double[] _onceX;
        readonly double[] _onceY;
        readonly double[] _twiceX;
        readonly double[] _twiceY;
        int _count;
        double _length;
        double _baseX;
        double _baseY;

        public MapTruckTrack(int maxPoints)
        {
            _at = new double[maxPoints];
            _x = new double[maxPoints];
            _y = new double[maxPoints];
            _onceX = new double[maxPoints];
            _onceY = new double[maxPoints];
            _twiceX = new double[maxPoints];
            _twiceY = new double[maxPoints];
        }

        /// <summary>Takes the road's points and the length reached at each (<see cref="MapRouteMesh.Measure"/>).</summary>
        public void Lay(Vector2[] points, float[] cumulative, int count)
        {
            _count = 0;
            _length = 0d;
            if (points == null || cumulative == null || count < 1)
                return;
            for (var i = 0; i < count; i++)
            {
                // Measured from the first point: small numbers keep the sums exact.
                var x = (double)points[i].x - points[0].x;
                var y = (double)points[i].y - points[0].y;
                if (i == 0)
                {
                    _baseX = points[0].x;
                    _baseY = points[0].y;
                    _at[0] = _x[0] = _y[0] = _onceX[0] = _onceY[0] = _twiceX[0] = _twiceY[0] = 0d;
                    _count = 1;
                    continue;
                }

                var last = _count - 1;
                var t = cumulative[i] - _at[last];
                if (t <= 1e-9d)
                    continue;
                _at[_count] = cumulative[i];
                _x[_count] = x;
                _y[_count] = y;
                _onceX[_count] = _onceX[last] + (_x[last] + x) * 0.5d * t;
                _onceY[_count] = _onceY[last] + (_y[last] + y) * 0.5d * t;
                _twiceX[_count] = _twiceX[last] + _onceX[last] * t + (2d * _x[last] + x) / 6d * t * t;
                _twiceY[_count] = _twiceY[last] + _onceY[last] * t + (2d * _y[last] + y) / 6d * t * t;
                _count++;
            }

            _length = _at[_count - 1];
        }

        /// <summary>
        /// The truck's place at <paramref name="length"/> along the road, its bends evened out over <paramref name="stretch"/>
        /// to each side. Before the start and past the end the way runs on as the road's mirror image, so it goes straight
        /// through both ends.
        /// </summary>
        public Vector2 At(float length, float stretch)
        {
            if (_count < 2)
                return new Vector2((float)_baseX, (float)_baseY);
            var w = System.Math.Max(1e-6d * _length, System.Math.Min(stretch, _length * 0.3d));
            var u = System.Math.Max(-_length * 0.7d, System.Math.Min(length, _length * 1.7d));
            Twice(u - w, out var ax, out var ay);
            Twice(u, out var bx, out var by);
            Twice(u + w, out var cx, out var cy);
            var k = 1d / (w * w);
            return new Vector2((float)(_baseX + (ax - 2d * bx + cx) * k), (float)(_baseY + (ay - 2d * by + cy) * k));
        }

        void Twice(double u, out double x, out double y)
        {
            if (u < 0d)
            {
                // The mirror image through the first point, which is the origin here.
                Inside(-u, out x, out y);
                x = -x;
                y = -y;
                return;
            }

            if (u <= _length)
            {
                Inside(u, out x, out y);
                return;
            }

            var over = u - _length;
            var end = _count - 1;
            Inside(_length - over, out x, out y);
            x = 2d * _twiceX[end] + _x[end] * over * over - x;
            y = 2d * _twiceY[end] + _y[end] * over * over - y;
        }

        void Inside(double u, out double x, out double y)
        {
            var low = 1;
            var high = _count - 1;
            while (low < high)
            {
                var mid = (low + high) >> 1;
                if (_at[mid] < u)
                    low = mid + 1;
                else
                    high = mid;
            }

            var i = low - 1;
            var t = u - _at[i];
            var span = _at[low] - _at[i];
            var dx = (_x[low] - _x[i]) / span;
            var dy = (_y[low] - _y[i]) / span;
            x = _twiceX[i] + t * (_onceX[i] + t * (_x[i] * 0.5d + t * dx / 6d));
            y = _twiceY[i] + t * (_onceY[i] + t * (_y[i] * 0.5d + t * dy / 6d));
        }
    }
}

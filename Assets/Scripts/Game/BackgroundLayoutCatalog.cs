using System;
using System.Collections.Generic;
using UnityEngine;

// 轮廓坐标以图片左上角为原点，范围为 0～1。
public sealed class BackgroundLayoutCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string key;
        public Sprite sprite;
        public List<Vector2> outline = new List<Vector2>();
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();
    private Sprite cachedSprite;
    private int cachedWidth, cachedHeight, cachedHash;
    private Rect cachedRect;
    private bool cachedResult, cacheReady;
    public IReadOnlyList<Entry> Entries => entries;
    public Entry Find(Sprite sprite) => entries.Find(e => e.sprite == sprite);
    public Entry FindByKey(string key) => string.IsNullOrEmpty(key) ? null : entries.Find(e => e.key == key);
    public Entry GetOrCreate(Sprite sprite)
    {
        var entry = Find(sprite);
        if (entry == null) { entry = new Entry { sprite = sprite }; entries.Add(entry); }
        return entry;
    }
    public void SetOutline(Sprite sprite, List<Vector2> points) =>
        GetOrCreate(sprite).outline = new List<Vector2>(points);

    public bool TryFit(Sprite sprite, int width, int height, out Rect rect)
    {
        var entry = Find(sprite);
        int hash = 17;
        if (entry?.outline != null)
            foreach (var point in entry.outline) hash = unchecked(hash * 31 + point.GetHashCode());
        if (cacheReady && cachedSprite == sprite && cachedWidth == width && cachedHeight == height && cachedHash == hash)
        {
            rect = cachedRect;
            return cachedResult;
        }
        cachedResult = CalculateFit(sprite, width, height, out cachedRect);
        cachedSprite = sprite;
        cachedWidth = width;
        cachedHeight = height;
        cachedHash = hash;
        cacheReady = true;
        rect = cachedRect;
        return cachedResult;
    }

    private bool CalculateFit(Sprite sprite, int width, int height, out Rect rect)
    {
        rect = default;
        var entry = Find(sprite);
        if (entry == null || entry.outline == null || entry.outline.Count < 3 ||
            !sprite || width < 1 || height < 1) return false;
        var poly = entry.outline;
        // 精确检查每条边是否进入矩形内部，避免凹多边形的凹口穿过矩形。
        bool Inside(Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], d = b - a, q = p - a;
                float cross = d.x * q.y - d.y * q.x;
                if (Mathf.Abs(cross) < 0.000001f && Vector2.Dot(q, p - b) <= 0f) return true;
                if ((a.y > p.y) != (b.y > p.y) &&
                    p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
        bool SegmentEnters(Vector2 a, Vector2 b, Rect box)
        {
            const float epsilon = 0.000001f;
            float l = box.xMin + epsilon, r = box.xMax - epsilon;
            float t = box.yMin + epsilon, bot = box.yMax - epsilon;
            if (l >= r || t >= bot) return false;
            Vector2 d = b - a;
            float enter = 0f, exit = 1f;
            bool Clip(float p, float q)
            {
                if (Mathf.Abs(p) < epsilon) return q >= 0f;
                float v = q / p;
                if (p < 0f) enter = Mathf.Max(enter, v); else exit = Mathf.Min(exit, v);
                return enter <= exit;
            }
            return Clip(-d.x, a.x - l) && Clip(d.x, r - a.x) &&
                   Clip(-d.y, a.y - t) && Clip(d.y, bot - a.y);
        }
        bool Fits(Rect box)
        {
            if (!Inside(new Vector2(box.xMin, box.yMin)) || !Inside(new Vector2(box.xMax, box.yMin)) ||
                !Inside(new Vector2(box.xMax, box.yMax)) || !Inside(new Vector2(box.xMin, box.yMax))) return false;
            for (int i = 0; i < poly.Count; i++)
                if (SegmentEnters(poly[i], poly[(i + 1) % poly.Count], box)) return false;
            return true;
        }
        float minX = 1f, minY = 1f, maxX = 0f, maxY = 0f;
        foreach (var p in poly)
        {
            if (float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.y) ||
                p.x < 0 || p.x > 1 || p.y < 0 || p.y > 1) return false;
            minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y);
            maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y);
        }
        float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
            if ((b - a).sqrMagnitude < 0.0000000001f) return false;
            for (int j = i + 1; j < poly.Count; j++)
            {
                if (j == i + 1 || (i == 0 && j == poly.Count - 1)) continue;
                Vector2 c = poly[j], d = poly[(j + 1) % poly.Count];
                float abC = Cross(b - a, c - a), abD = Cross(b - a, d - a);
                float cdA = Cross(d - c, a - c), cdB = Cross(d - c, b - c);
                if (abC * abD < 0f && cdA * cdB < 0f) return false;
                bool OnSegment(Vector2 p, Vector2 x, Vector2 y, float cross) =>
                    Mathf.Abs(cross) < 0.000001f && Vector2.Dot(p - x, p - y) <= 0f;
                if (OnSegment(c, a, b, abC) || OnSegment(d, a, b, abD) ||
                    OnSegment(a, c, d, cdA) || OnSegment(b, c, d, cdB)) return false;
            }
        }
        float aspect = ((float)width / height) * (sprite.rect.height / sprite.rect.width);
        float best = 0f;
        // 均匀采样中心，再细化最佳中心，保证得到的矩形确实位于轮廓内。
        Vector2 center = new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f);
        void Search(Vector2 origin, Vector2 span, int count)
        {
            for (int y = 0; y <= count; y++)
            for (int x = 0; x <= count; x++)
            {
                Vector2 c = origin + Vector2.Scale(span, new Vector2((float)x / count, (float)y / count));
                if (!Inside(c)) continue;
                float low = best, high = Mathf.Min(maxY - minY, (maxX - minX) / aspect);
                if (high <= low) continue;
                for (int k = 0; k < 16; k++)
                {
                    float h = (low + high) * 0.5f;
                    var test = new Rect(c.x - h * aspect * 0.5f, c.y - h * 0.5f, h * aspect, h);
                    if (Fits(test)) low = h; else high = h;
                }
                if (low <= best || !Fits(new Rect(c.x - low * aspect * 0.5f, c.y - low * 0.5f, low * aspect, low))) continue;
                best = low; center = c;
            }
        }
        var size = new Vector2(maxX - minX, maxY - minY);
        if (size.x <= 0 || size.y <= 0 || aspect <= 0) return false;
        Search(new Vector2(minX, minY), size, 32);
        for (int pass = 0; pass < 3 && best > 0; pass++)
        {
            size /= 16f;
            Search(center - size, size * 2f, 16);
        }
        if (best < 0.0001f) return false;
        best *= 0.999f;
        rect = new Rect(center.x - best * aspect * 0.5f, center.y - best * 0.5f, best * aspect, best);
        return true;
    }
}

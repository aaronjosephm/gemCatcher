using UnityEngine;

public static class PerfectCatchChecks
{
    [UnityEditor.MenuItem("Tools/Gem Catch/Check perfect catches")]
    public static void Run()
    {
        foreach (float width in new[] { .5f, 1f, 4f })
        {
            foreach (int sign in new[] { -1, 1 })
            {
                if (!CatchZone.IsCentered(0, width)
                    || !CatchZone.IsCentered(sign * .15f * width, width)
                    || CatchZone.IsCentered(sign * .151f * width, width))
                    throw new System.Exception("Perfect catch boundary failed");
            }
        }
        if (UnityEditor.EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Run these checks outside Play Mode.");
        ComboManager.ClearSilently();
        try
        {
            foreach (int bonus in new[] { 10, 15, 20, 25, 30, 30 })
                if (ComboManager.RegisterPrecision(true, 20) != bonus)
                    throw new System.Exception("Unexpected perfect streak award");
            ComboManager.CompleteChargeCycle();
            if (ComboManager.PerfectCount != 6 || ComboManager.RegisterPrecision(false, 20) != 0
                || ComboManager.PerfectCount != 0 || ComboManager.RegisterPrecision(true, 60) != 30)
                throw new System.Exception("Precision reset or multiplier failed");
            ComboManager.Break();
            if (ComboManager.PerfectCount != 0) throw new System.Exception("Hit did not break precision");
        }
        finally { ComboManager.ClearSilently(); }
        Debug.Log("Perfect catch boundary and streak checks passed");
    }
}

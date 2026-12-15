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
        Debug.Log("Perfect catch boundary checks passed");
    }
}

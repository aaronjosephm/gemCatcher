using UnityEngine;
using UnityEngine.UI;

// Refit after safe-area or window changes without measuring every frame.
public sealed class MenuGridFit : MonoBehaviour
{
    void OnEnable() => Fit();
    void OnRectTransformDimensionsChange() => Fit();

    void Fit()
    {
        var rect = (RectTransform)transform;
        if (!rect.parent || rect.rect.width <= 0) return;
        if (TryGetComponent<GridLayoutGroup>(out var grid))
        {
            int columns = grid.constraintCount;
            float width = (rect.rect.width-grid.padding.horizontal-grid.spacing.x*(columns-1))/columns;
            grid.cellSize = new Vector2(Mathf.Max(1,width),Mathf.Max(1,width*.81f));
        }
        else
        {
            var area = ((RectTransform)rect.parent).rect;
            rect.localScale = Vector3.one*Mathf.Min(1,area.width*.93f/rect.rect.width,area.height*.51f/1000);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

public class UIMultiImage : MonoBehaviour
{
    public Sprite[] Images;
    public int imageIndex;
    public Image target;
    public bool setNativeSize = false;
    public float pivotX1 = 0.5f;
    public float pivotX2 = 0.5f;
    // Start is called before the first frame update
    void Start()
    {
        SetImageIndex(imageIndex);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    
    public void SetImageIndex(int index = 0)
    {
        if (target == null || Images.Length <= 0) {
            return;
        }
        if (index < 0 || index >= Images.Length) {
            index = 0;
            Log.Error($"SetImageIndex called with index out of range, index: {index}, max index: {Images.Length}");
        }
        imageIndex = index;
        target.sprite = Images[imageIndex];
        if (setNativeSize) {
            target.SetNativeSize();
        }
        
    }
    
    private void SetCustomPivot(float x, string spriteName)
    {
        var rectTransform = GetComponent<RectTransform>();
        //修改pivot的x为底边的中心
        if (GetComponent<Image>()?.sprite.name == spriteName)
        {
            rectTransform.pivot = new Vector2(x, rectTransform.pivot.y);
        }
    }
    
    public void SetImageSprite(int index, Sprite sprite)
    {
        if (index < Images.Length) {
            Images[index] = sprite;
        }
    }
    
    public void Clear(){
        target.sprite = null;   
    }
}

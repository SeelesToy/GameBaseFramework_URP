using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlacedItem : MonoBehaviour
{
    public Bounds placementBounds;

    private Vector2Int _gridPosition;
    private Vector2Int _gridSize;
    private bool _isInit = false;
    
    public RectInt GridRect => new RectInt(_gridPosition, _gridSize);


    public void Init(Vector2Int position, Vector2Int size)
    {
        if (_isInit) return;
        if (size.x <= 0 || size.y <= 0)
            return;
        _isInit = true;
        _gridPosition = position;
        _gridSize = size;

    }
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}

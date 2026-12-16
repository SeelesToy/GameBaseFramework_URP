using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIInventoryItem : ItemBase
{
    private Image _image;
    private Sprite _loadedIcon;
    private TMP_Text _amount;

    private void Awake()
    {
        cfgId = 0;
        _image = GetComponent<Image>();
        var color = _image.color;
        color.a = 1f;
        _image.color = color;
        _image.enabled = false;

        _amount = GetComponentInChildren<TMP_Text>(true);
        _amount.enabled = false;
    }
    

    public void Refresh(SlotData data)
    {
        if (data.IsEmpty)
        {
            ClearIcon();
            _amount.enabled = false;
            return;
        }

        if (cfgId != data.item.Id)
        {
            ClearIcon();
            cfgId = data.item.Id;
            _loadedIcon = GameModule.Resource.LoadAsset<Sprite>(UIPath.IconPath + data.item.Icon + ".png");
            _image.sprite = _loadedIcon;
            _image.enabled = _loadedIcon != null;
        }

        _amount.enabled = data.item.MaxHeap > 1;
        if (_amount.enabled)
        {
            if (!_amount.gameObject.activeSelf)
                _amount.gameObject.SetActive(true);
            _amount.text = data.amount.ToString();
        }
    }

    private void ClearIcon()
    {
        cfgId = 0;
        if (_image != null)
        {
            _image.enabled = false;
            _image.sprite = null;
        }
        if (_loadedIcon != null && GameModule.Resource != null)
            GameModule.Resource.UnloadAsset(_loadedIcon);
        _loadedIcon = null;
    }

    private void OnDestroy()
    {
        ClearIcon();
    }
}

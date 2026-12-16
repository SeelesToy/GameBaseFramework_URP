using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>跟随战斗场景，首次打开时才创建调试界面。</summary>
[DefaultExecutionOrder(-100)]
public sealed class GMPanel : MonoBehaviour
{
    private PlayerInventory _inventory;
    private PlayerController _controller;
    private GMPanelView _view;
    private bool _open;
    private bool _controllerEnabled;
    private bool _cursorVisible;
    private CursorLockMode _cursorLock;
    private GameObject _previousSelection;

    public static GMPanel Create(GameObject player)
    {
        var root = new GameObject("GMPanel", typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(root, player.scene);
        var panel = root.AddComponent<GMPanel>();
        panel._controller = player.GetComponent<PlayerController>();
        panel._inventory = player.GetComponent<PlayerInventory>();
        return panel;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            if (_open)
                Close();
            else
                Open();
        }
        else if (_open && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
    }

    private void Open()
    {
        if (_view == null)
            _view = new GMPanelView(gameObject, Execute);

        _previousSelection = EventSystem.current?.currentSelectedGameObject;
        _cursorLock = Cursor.lockState;
        _cursorVisible = Cursor.visible;
        if (_controller != null)
        {
            _controllerEnabled = _controller.enabled;
            _controller.enabled = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _open = true;
        _view.Show();
    }

    private void Execute(GMCommand command, string input)
    {
        if (!_open)
            return;

        try
        {
            _view.ShowResult(command.Execute(_inventory, input));
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            _view.ShowResult(new GMCommand.Result("执行异常，请先检查物品栏和控制台"));
        }
    }

    private void Close()
    {
        if (!_open)
            return;
        _open = false;
        _view.Hide();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_previousSelection != null &&
                _previousSelection.activeInHierarchy ? _previousSelection : null);
        _previousSelection = null;
        if (_controller != null)
            _controller.enabled = _controllerEnabled;
        Cursor.lockState = _cursorLock;
        Cursor.visible = _cursorVisible;
    }

    private void OnDisable()
    {
        Close();
    }

    private void OnDestroy()
    {
        _view?.Dispose();
    }
}

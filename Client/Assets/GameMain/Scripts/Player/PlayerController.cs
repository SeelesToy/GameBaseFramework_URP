using System;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("角色模型绑定")]
    public Transform eyes;
    public Transform playerFace;
    public GameObject playerModel;
    [Header("移动参数")]
    public float minPitch = -60f;   // 抬头上限
    public float maxPitch = 45f;    // 低头上限
    public float sensitivityX = 1f;
    public float sensitivityY = 0.1f;
    public float speed = 0.5f;
    public Vector3 Forward {get; private set;}
    public Vector3 Right {get; private set;}
    
    private float pitch;

    private PlayerInventory _inventory;
    private static readonly KeyCode[] SlotKeys =
    {
        KeyCode.Alpha1,
        KeyCode.Alpha2,
        KeyCode.Alpha3,
        KeyCode.Alpha4,
        KeyCode.Alpha5,
        KeyCode.Alpha6,
        KeyCode.Alpha7,
        KeyCode.Alpha8,
        KeyCode.Alpha9,
        KeyCode.Alpha0
    };

    private void Awake()
    {
        _inventory = GetComponent<PlayerInventory>();
    }

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        RotateBody();
        RotateView();
        Forward = playerModel.transform.forward;
        Right = playerModel.transform.right;
        Move();
        SwitchInventorySlot();
    }

    //获取鼠标移动以转动身体
    private void RotateBody()
    {
        playerModel.transform.Rotate(Vector3.up, Input.GetAxis("Mouse X") * sensitivityX);
    }

    //限制玩家抬头与低头角度
    private void RotateView()
    {
        pitch -= Input.GetAxis("Mouse Y") * sensitivityY;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        // 计算相对于角色朝向的视线方向
        Vector3 localDirection = Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;

        Vector3 worldDirection = playerModel.transform.TransformDirection(localDirection);

        // 将注视点放到眼睛沿视线方向前方一米处
        playerFace.position = eyes.position + worldDirection;
    }

    void Move()
    {
        float horizontal = Input.GetAxisRaw("Horizontal"); // A、D
        float vertical = Input.GetAxisRaw("Vertical");     // W、S
        
        Vector3 forward = Forward;
        Vector3 right = Right;
        
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();
        
        
        Vector3 direction = forward * vertical + right * horizontal;
        direction = Vector3.ClampMagnitude(direction, 1f);
        
        transform.position += direction * (speed * Time.deltaTime);
    }
    
    private void SwitchInventorySlot()
    {
        for (int i = 0; i < SlotKeys.Length; i++)
        {
            if (Input.GetKeyDown(SlotKeys[i]))
            {
                _inventory.SelectSlot(i);
                break;
            }
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    [Header("Input Actions")]
    [SerializeField] private InputActionReference lookAction; // Value, Vector2

    [Header("Target")]
    [SerializeField] private Transform target;                // Перетащи сюда игрока
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.5f, 0f); // Точка фокуса (плечи/голова)
    [SerializeField] private float distance = 4.5f;           // Расстояние от камеры до игрока

    [Header("Look")]
    [SerializeField] private float sensitivity = 0.1f;
    [SerializeField] private float minPitch = -30f;           // Ограничение взгляда снизу вверх
    [SerializeField] private float maxPitch = 70f;            // Ограничение взгляда сверху вниз
    [SerializeField] private bool lockCursor = true;

    private float yaw;   // Поворот влево-вправо (вокруг оси Y)
    private float pitch = 15f; // Наклон вверх-вниз (вокруг оси X)
    private bool inputReady;

    private void Awake()
    {
        inputReady = lookAction != null && target != null;
        if (!inputReady)
            Debug.LogError("Assign Look Action and/or Target (Player) in the Inspector.", this);

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Чтобы на старте камера сразу встала за спиной рыцаря
        if (target != null)
            yaw = target.eulerAngles.y;
    }

    private void OnEnable()
    {
        if (!inputReady) return;
        lookAction.action.Enable();
    }

    private void OnDisable()
    {
        if (!inputReady) return;
        lookAction.action.Disable();
    }

    // ВАЖНО: именно LateUpdate, а не Update!
    private void LateUpdate()
    {
        if (!inputReady) return;

        // 1. Читаем движение мыши и накапливаем оба угла
        Vector2 look = lookAction.action.ReadValue<Vector2>() * sensitivity;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);

        // 2. Собираем из двух углов готовый поворот камеры
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        // 3. Вычисляем точку, вокруг которой крутится камера (район плеч рыцаря)
        Vector3 focusPoint = target.position + Vector3.up * targetOffset.y + (rotation * Vector3.right) * targetOffset.x;

        // 4. Отступаем от этой точки назад вдоль направления камеры
        Vector3 backDirection = rotation * Vector3.forward;
        Vector3 position = focusPoint - backDirection * distance;

        // 5. Применяем поворот и позицию к самой камере
        transform.rotation = rotation;
        transform.position = position;
    }
}
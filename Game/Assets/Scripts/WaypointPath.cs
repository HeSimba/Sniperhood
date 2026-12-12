using UnityEngine;

/// <summary>
/// Маршрут из точек (waypoints). Повесь на пустой объект, а точки сделай его дочерними пустыми объектами.
/// Порядок точек = порядок дочерних объектов в иерархии. В сцене маршрут рисуется голубой линией с номерами.
/// Чтобы человек ходил по маршруту, перетащи этот объект в поле Path у CrowdAgent.
/// </summary>
public class WaypointPath : MonoBehaviour
{
    public enum Mode
    {
        Loop,      // дошёл до последней точки - идёт к первой и так по кругу
        PingPong,  // туда-обратно
        Once       // дошёл до конца и остановился
    }

    [SerializeField] Mode mode = Mode.Loop;

    public int Count => transform.childCount;

    public Vector3 GetPoint(int index)
    {
        return transform.GetChild(Mathf.Clamp(index, 0, Count - 1)).position;
    }

    public int RandomIndex()
    {
        return Count > 0 ? Random.Range(0, Count) : 0;
    }

    /// <summary>
    /// Переходит к следующей точке маршрута. dir нужен только для режима PingPong.
    /// Возвращает false, если маршрут закончился (режим Once) или в нём меньше двух точек.
    /// </summary>
    public bool Advance(ref int index, ref int dir)
    {
        int count = Count;
        if (count <= 1) return false;

        switch (mode)
        {
            case Mode.Loop:
                index = (index + 1) % count;
                return true;

            case Mode.PingPong:
                if (index + dir >= count || index + dir < 0)
                    dir = -dir;
                index += dir;
                return true;

            default: // Once
                if (index + 1 >= count) return false;
                index++;
                return true;
        }
    }

    void OnDrawGizmos()
    {
        int count = Count;
        if (count == 0) return;

        Gizmos.color = Color.cyan;

        for (int i = 0; i < count; i++)
        {
            Vector3 p = GetPoint(i);
            Gizmos.DrawSphere(p, 0.2f);

#if UNITY_EDITOR
            UnityEditor.Handles.Label(p + Vector3.up * 0.5f, i.ToString());
#endif

            if (i < count - 1)
                Gizmos.DrawLine(p, GetPoint(i + 1));
        }

        if (mode == Mode.Loop && count > 2)
            Gizmos.DrawLine(GetPoint(count - 1), GetPoint(0));
    }
}
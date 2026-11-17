namespace InkFlow.Input;

public enum PointerKind : byte { Pen = 0, Mouse = 1, Touch = 2 }

/// <summary>One raw input event, before stabilization.</summary>
public readonly record struct InkPacket(
    double X, double Y, double RawPressure,
    PointerKind Source, long TimestampUs);

/// <summary>
/// Raised for pen-down / mouse-down. Move/Up only fire for the pointer that started the stroke.
/// </summary>
public interface IPointerSink
{
    void OnDown(in InkPacket packet);
    void OnMove(in InkPacket packet);
    void OnUp(in InkPacket packet);
}

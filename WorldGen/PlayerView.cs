using Godot;

public partial class PlayerView : ColorRect
{
    public override void _Ready()
    {
        Color = Colors.White;
        CustomMinimumSize = new Vector2(16, 28);
        Size = new Vector2(16, 28);

        // Игрок не должен перехватывать клики мыши
        MouseFilter = MouseFilterEnum.Ignore;

        // Рисуем поверх всего и не зависим от контейнеров
        TopLevel = true;
        ZIndex = 100;
    }
}
#nullable enable
using Godot;
using SubstanceAbuse.UI;

namespace SubstanceAbuse.WorldGen;

/// <summary>Маркер игрока на карте: процедурный силуэт-жетон.</summary>
public partial class PlayerView : SilhouetteIcon
{
	public const float TokenWidth = 22f;
	public const float TokenHeight = 32f;

	public PlayerView()
	{
		Kind = SilhouetteKind.PlayerToken;
		CustomMinimumSize = new Vector2(TokenWidth, TokenHeight);
		Size = new Vector2(TokenWidth, TokenHeight);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public override void _Ready()
	{
		// Рисуем поверх контейнеров карты и не перехватываем клики.
		TopLevel = true;
		ZIndex = 100;
		MouseFilter = MouseFilterEnum.Ignore;
		QueueRedraw();
	}
}

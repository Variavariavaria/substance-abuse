#nullable enable
using Godot;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
namespace SubstanceAbuse.GameCore;

public partial class RNG : Node
{
	private Godot.RandomNumberGenerator _rng = new Godot.RandomNumberGenerator();

	/// <summary>Строковый сид, которым в последний раз инициализировали генератор.</summary>
	public string CurrentSeed { get; private set; } = "";

	public void SetSeed(string stringSeed)
	{
		CurrentSeed = stringSeed ?? "";
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(CurrentSeed));
		_rng.Seed = BitConverter.ToUInt64(hash, 0);
	}

	public int Range(int min, int max) => _rng.RandiRange(min, max);
	public float RangeF(float min, float max) => _rng.RandfRange(min, max);
	public T PickWeighted<T>(IReadOnlyList<(T item, float weight)> pool)
	{
		float total = 0f;
		foreach (var (_, w) in pool) total += w;
		float roll = _rng.RandfRange(0f, total);
		float acc = 0f;
		foreach (var (item, w) in pool)
		{
			acc += w;
			if (roll <= acc) return item;
		}
		return pool[^1].item;
	}
}

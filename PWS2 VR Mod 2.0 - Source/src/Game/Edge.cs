namespace PowerWashVR.Game;

internal struct Edge
{
	internal bool Down;

	internal bool Pressed;

	internal bool Released;

	internal void Update(bool down)
	{
		Pressed = down && !Down;
		Released = !down && Down;
		Down = down;
	}

	internal void Update(float value, float on = 0.6f, float off = 0.4f)
	{
		Update(Down ? (value > off) : (value > on));
	}

	internal void Clear()
	{
		this = default;
	}
}

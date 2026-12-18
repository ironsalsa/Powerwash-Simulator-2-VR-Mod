using System;
using System.Text;

namespace PowerWashVR;

internal static class Sha256
{
	private static readonly uint[] K = new uint[64]
	{
		1116352408u, 1899447441u, 3049323471u, 3921009573u, 961987163u, 1508970993u, 2453635748u, 2870763221u, 3624381080u, 310598401u,
		607225278u, 1426881987u, 1925078388u, 2162078206u, 2614888103u, 3248222580u, 3835390401u, 4022224774u, 264347078u, 604807628u,
		770255983u, 1249150122u, 1555081692u, 1996064986u, 2554220882u, 2821834349u, 2952996808u, 3210313671u, 3336571891u, 3584528711u,
		113926993u, 338241895u, 666307205u, 773529912u, 1294757372u, 1396182291u, 1695183700u, 1986661051u, 2177026350u, 2456956037u,
		2730485921u, 2820302411u, 3259730800u, 3345764771u, 3516065817u, 3600352804u, 4094571909u, 275423344u, 430227734u, 506948616u,
		659060556u, 883997877u, 958139571u, 1322822218u, 1537002063u, 1747873779u, 1955562222u, 2024104815u, 2227730452u, 2361852424u,
		2428436474u, 2756734187u, 3204031479u, 3329325298u
	};

	private static uint Rotr(uint x, int n)
	{
		return (x >> n) | (x << 32 - n);
	}

	internal static string Hex(byte[] data)
	{
		uint[] h = new uint[8] { 1779033703u, 3144134277u, 1013904242u, 2773480762u, 1359893119u, 2600822924u, 528734635u, 1541459225u };
		long length = data.LongLength;
		byte[] padded = new byte[(length + 9 + 63) / 64 * 64];
		Array.Copy(data, padded, length);
		padded[length] = 128;
		ulong bits = (ulong)(length * 8);
		for (int index = 0; index < 8; index++)
		{
			padded[padded.Length - 1 - index] = (byte)(bits >> 8 * index);
		}
		uint[] w = new uint[64];
		for (int chunk = 0; chunk < padded.Length; chunk += 64)
		{
			for (int i = 0; i < 16; i++)
			{
				w[i] = (uint)((padded[chunk + i * 4] << 24) | (padded[chunk + i * 4 + 1] << 16) | (padded[chunk + i * 4 + 2] << 8) | padded[chunk + i * 4 + 3]);
			}
			for (int j = 16; j < 64; j++)
			{
				uint s0 = Rotr(w[j - 15], 7) ^ Rotr(w[j - 15], 18) ^ (w[j - 15] >> 3);
				uint s1 = Rotr(w[j - 2], 17) ^ Rotr(w[j - 2], 19) ^ (w[j - 2] >> 10);
				w[j] = w[j - 16] + s0 + w[j - 7] + s1;
			}
			uint a = h[0];
			uint b = h[1];
			uint c = h[2];
			uint d = h[3];
			uint e = h[4];
			uint f = h[5];
			uint g = h[6];
			uint hh = h[7];
			for (int k = 0; k < 64; k++)
			{
				uint t1 = hh + (Rotr(e, 6) ^ Rotr(e, 11) ^ Rotr(e, 25)) + ((e & f) ^ (~e & g)) + K[k] + w[k];
				uint t2 = (Rotr(a, 2) ^ Rotr(a, 13) ^ Rotr(a, 22)) + ((a & b) ^ (a & c) ^ (b & c));
				hh = g;
				g = f;
				f = e;
				e = d + t1;
				d = c;
				c = b;
				b = a;
				a = t1 + t2;
			}
			h[0] += a;
			h[1] += b;
			h[2] += c;
			h[3] += d;
			h[4] += e;
			h[5] += f;
			h[6] += g;
			h[7] += hh;
		}
		StringBuilder text = new StringBuilder(64);
		uint[] array = h;
		foreach (uint word in array)
		{
			text.Append(word.ToString("x8"));
		}
		return text.ToString();
	}
}

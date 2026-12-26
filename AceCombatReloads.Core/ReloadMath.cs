using System;

namespace AceCombatReloads.Core;

public static class ReloadMath
{
	public static int GunChunk(int fullAmmo, float fraction, int weaponCount)
	{
		weaponCount = Math.Max(1, weaponCount);
		int num = (int)Math.Round((float)fullAmmo * fraction);
		return Math.Max(weaponCount, num - num % weaponCount);
	}

	public static int FloorToMultiple(int amount, int multiple)
	{
		if (multiple <= 1)
		{
			return amount;
		}
		return amount - amount % multiple;
	}

	// A weapon's own reserve, raised to a number of full loads for aircraft that carry many. 0 stays 0: no reloads.
	public static int ScaledReserve(int reserve, int fullAmmo, float minFullLoads)
	{
		return reserve <= 0 ? reserve : Math.Max(reserve, (int)Math.Round((float)fullAmmo * minFullLoads));
	}
}

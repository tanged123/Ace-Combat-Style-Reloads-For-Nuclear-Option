using System.Collections.Generic;
using AceCombatReloads.Core;
using UnityEngine;

namespace AceCombatReloads.Game;

public static class WeaponRules
{
	// Per weapon type: whether it is excluded from reloads, and its table entry (null = unlisted).
	// Flags = the modded-weapon settings it was resolved with, so changing them re-resolves it.
	private static readonly Dictionary<WeaponInfo, Rule> _cache = new Dictionary<WeaponInfo, Rule>();

	private struct Rule
	{
		public bool NoReload;

		public WeaponEntry Entry;

		public int Flags;
	}

	// Stock weapons with a table entry, used to give modded weapons the values of the closest one.
	private static List<(WeaponInfo Info, WeaponEntry Entry)> _stock;

	private static readonly HashSet<string> _warned = new HashSet<string>();

	private static bool _dumped;

	public static Category Classify(WeaponStation station, Settings s)
	{
		if (station == null || station.Weapons == null || station.Weapons.Count == 0)
		{
			return Category.None;
		}
		WeaponInfo weaponInfo = station.WeaponInfo;
		if ((Object)(object)weaponInfo == (Object)null || station.Cargo)
		{
			return Category.None;
		}
		if (weaponInfo.cargo || weaponInfo.troops || weaponInfo.sling || weaponInfo.jammer || weaponInfo.energy || weaponInfo.massPerRound <= 0f)
		{
			return Category.None;
		}
		if (weaponInfo.nuclear && !s.AllowNuclear.Value)
		{
			return Category.None;
		}
		if (!weaponInfo.gun)
		{
			return Category.Ordnance;
		}
		return Category.Gun;
	}

	public static StationParams For(WeaponStation station, int fullAmmo, Settings s)
	{
		StationParams result = new StationParams
		{
			Category = Classify(station, s),
			Multiple = 1,
			Chunk = 1
		};
		if (result.Category == Category.None)
		{
			return result;
		}
		WeaponInfo weaponInfo = station.WeaponInfo;
		int flags = (s.ModdedAutoMatch.Value ? 1 : 0) | (s.ReloadDropTanks.Value ? 2 : 0);
		if (!_cache.TryGetValue(weaponInfo, out var rule) || rule.Flags != flags)
		{
			rule = Resolve(station, weaponInfo, result.Category, s);
			rule.Flags = flags;
			_cache[weaponInfo] = rule;
		}
		if (rule.NoReload)
		{
			result.Category = Category.None;
			return result;
		}
		WeaponEntry weaponEntry = rule.Entry;
		if (result.Category == Category.Gun)
		{
			result.Multiple = Mathf.Max(1, station.Weapons.Count);
			if (weaponEntry != null)
			{
				result.Reserve = weaponEntry.Reserve.Value;
				result.ReloadTime = weaponEntry.Seconds.Value;
				result.Chunk = result.Multiple;
			}
			else
			{
				result.Reserve = Mathf.RoundToInt((float)fullAmmo * s.GunReserveLoads.Value);
				result.ReloadTime = s.GunChunkSeconds.Value;
				result.Chunk = ReloadMath.GunChunk(fullAmmo, s.GunChunkFraction.Value, result.Multiple);
			}
		}
		else if (weaponEntry != null)
		{
			result.Reserve = weaponEntry.Reserve.Value;
			result.ReloadTime = weaponEntry.Seconds.Value;
		}
		else
		{
			result.Reserve = s.UnlistedReserve.Value;
			result.ReloadTime = s.UnlistedSeconds.Value;
		}
		if (result.Category == Category.Ordnance)
		{
			result.Reserve = ReloadMath.ScaledReserve(result.Reserve, fullAmmo, s.OrdnanceReserveLoads.Value);
		}
		result.Consecutive = result.Category == Category.Gun || (weaponEntry != null && weaponEntry.Name == WeaponTable.AlwaysConsecutive) || s.ConsecutiveOrdnance.Value;
		if (s.TryGetOverride(weaponInfo.weaponName, weaponInfo.shortName, fullAmmo, result.Category == Category.Gun, out var reserve, out var time))
		{
			result.Reserve = reserve;
			result.ReloadTime = time;
		}
		result.Reserve = Mathf.RoundToInt((float)result.Reserve * s.ReserveMultiplier.Value);
		result.ReloadTime = Mathf.Max(0.1f, result.ReloadTime * s.ReloadTimeMultiplier.Value);
		if (result.Reserve <= 0)
		{
			result.Category = Category.None;
		}
		return result;
	}

	private static Rule Resolve(WeaponStation station, WeaponInfo info, Category category, Settings s)
	{
		if (s.IsNoReload(info.weaponName, info.shortName))
		{
			return new Rule { NoReload = true };
		}
		string key = info.weaponName + "|" + info.shortName;
		if (!s.ReloadDropTanks.Value && IsDropTank(station, info))
		{
			if (_warned.Add(key))
			{
				Plugin.Log.LogInfo((object)$"[weapons] '{info.weaponName}' (short '{info.shortName}') is a drop tank: not reloaded (see Modded weapons > ReloadDropTanks)");
			}
			return new Rule { NoReload = true };
		}
		DumpWeapons(s);
		WeaponEntry value = s.FindWeapon(info.weaponName, info.shortName);
		if (value == null)
		{
			if (category == Category.Ordnance)
			{
				WeaponEntry match = s.ModdedAutoMatch.Value ? ClosestStock(info, s) : null;
				if (_warned.Add(key))
				{
					if (match != null)
					{
						Plugin.Log.LogInfo((object)($"[weapons] modded weapon '{info.weaponName}' (short '{info.shortName}', {info.massPerRound:0}kg) uses the values of '{match.Name}': " + $"reserve {match.Reserve.Value}, {match.Seconds.Value:0.#}s. To change it, add '{info.weaponName}=reserve,seconds' under Per-weapon overrides."));
					}
					else
					{
						Plugin.Log.LogWarning((object)($"[weapons] no table entry for '{info.weaponName}' (short '{info.shortName}'); using the unlisted-weapon settings. " + "If this weapon is in the table, its name differs: add an entry under Per-weapon overrides."));
					}
				}
				value = match;
			}
		}
		else if (s.VerboseLog.Value && _warned.Add(key))
		{
			Plugin.Log.LogInfo((object)$"[weapons] '{info.weaponName}' (short '{info.shortName}') -> table entry '{value.Name}'");
		}
		return new Rule { Entry = value };
	}

	// Drop tanks added by mods (e.g. Aryx Weaponry Pack's AryxDropTank) are fired like missiles, so the game
	// sees them as ordnance. Reloading one would hand back a full tank of fuel, so they are left alone.
	private static bool IsDropTank(WeaponStation station, WeaponInfo info)
	{
		if (ContainsAny(info.weaponName, "drop tank", "droptank", "fuel tank") || ContainsAny(((Object)info).name, "droptank", "drop_tank", "fueltank"))
		{
			return true;
		}
		foreach (Weapon weapon in station.Weapons)
		{
			if ((Object)(object)weapon == (Object)null)
			{
				continue;
			}
			if (weapon.GetType().Name.IndexOf("DropTank", System.StringComparison.OrdinalIgnoreCase) >= 0 || (Object)(object)weapon.GetComponent<FuelTank>() != (Object)null)
			{
				return true;
			}
		}
		return false;
	}

	private static bool ContainsAny(string text, params string[] parts)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		foreach (string value in parts)
		{
			if (text.IndexOf(value, System.StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}
		}
		return false;
	}

	// Whether the weapon is made for aircraft (true) or for targets on the surface (false); null when its mod gave it no ratings.
	private static bool? IsAntiAir(WeaponInfo info)
	{
		RoleIdentity rating = info.effectiveness;
		float surface = Mathf.Max(rating.antiSurface, rating.antiRadar);
		if (rating.antiAir <= 0f && surface <= 0f)
		{
			return null;
		}
		return rating.antiAir > surface;
	}

	// The stock table weapon most like this one: same kind (missile or bomb), same targets (aircraft or surface),
	// same nuclear flag, nearest weight. Weight alone would give a heavy air-to-air missile the values of an AGM.
	private static WeaponEntry ClosestStock(WeaponInfo info, Settings s)
	{
		if (_stock == null)
		{
			_stock = new List<(WeaponInfo, WeaponEntry)>();
			HashSet<WeaponEntry> seen = new HashSet<WeaponEntry>();
			WeaponInfo[] array = Resources.FindObjectsOfTypeAll<WeaponInfo>();
			foreach (WeaponInfo val in array)
			{
				if ((Object)(object)val == (Object)null || val.gun || val.massPerRound <= 0f || val.cargo || val.troops || val.sling || val.jammer || val.energy || s.IsNoReload(val.weaponName, val.shortName))
				{
					continue;
				}
				WeaponEntry entry = s.FindWeapon(val.weaponName, val.shortName);
				if (entry != null && entry.Name != WeaponTable.AlwaysConsecutive && seen.Add(entry))
				{
					_stock.Add((val, entry));
				}
			}
			// Same order on every machine, so ties resolve the same way.
			_stock.Sort((a, b) => string.CompareOrdinal(a.Entry.Name, b.Entry.Name));
			if (s.VerboseLog.Value)
			{
				Plugin.Log.LogInfo((object)$"[weapons] {_stock.Count} stock weapons available to match modded weapons against");
			}
		}
		WeaponEntry best = null;
		float bestScore = float.MaxValue;
		float mass = Mathf.Max(1f, info.massPerRound);
		bool? antiAir = IsAntiAir(info);
		foreach (var (stock, entry2) in _stock)
		{
			float score = Mathf.Abs(Mathf.Log(mass / Mathf.Max(1f, stock.massPerRound)));
			if (stock.missile != info.missile || stock.bomb != info.bomb)
			{
				score += 4f;
			}
			bool? stockAntiAir = IsAntiAir(stock);
			if (antiAir.HasValue && stockAntiAir.HasValue && antiAir != stockAntiAir)
			{
				score += 4f;
			}
			if (stock.nuclear != info.nuclear)
			{
				score += 8f;
			}
			if (score < bestScore)
			{
				bestScore = score;
				best = entry2;
			}
		}
		return best;
	}

	private static void DumpWeapons(Settings s)
	{
		if (_dumped || !s.VerboseLog.Value)
		{
			return;
		}
		_dumped = true;
		HashSet<string> hashSet = new HashSet<string>();
		WeaponInfo[] array = Resources.FindObjectsOfTypeAll<WeaponInfo>();
		foreach (WeaponInfo val in array)
		{
			if (!((Object)(object)val == (Object)null) && !(val.massPerRound <= 0f) && !val.cargo && !val.troops && !val.sling && !val.jammer && !val.energy && hashSet.Add(((Object)val).name))
			{
				Plugin.Log.LogInfo((object)($"[weapons] {val.weaponName} ({val.shortName}) cost={val.costPerRound} mass={val.massPerRound} " + $"gun={val.gun} missile={val.missile} bomb={val.bomb} nuclear={val.nuclear}"));
			}
		}
	}

	public static void ResetCache()
	{
		_cache.Clear();
		_stock = null;
		_dumped = false;
	}

	public static int FullAmmo(WeaponStation station)
	{
		int num = 0;
		foreach (Weapon weapon in station.Weapons)
		{
			if ((Object)(object)weapon != (Object)null)
			{
				num += weapon.GetFullAmmo();
			}
		}
		return num;
	}

	public static bool HasLostMount(WeaponStation station)
	{
		foreach (Weapon weapon in station.Weapons)
		{
			if ((Object)(object)weapon != (Object)null && !weapon.IsAttached() && weapon.GetAmmoTotal() < weapon.GetFullAmmo())
			{
				return true;
			}
		}
		return false;
	}
}

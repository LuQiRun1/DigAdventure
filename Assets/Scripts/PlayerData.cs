using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using System.IO;
public class PlayerData
{
private static PlayerData i;public static PlayerData I
{
get
{
if (i == null) {
i = new PlayerData();
i.Load();
}
return i;
}
}
private zint curLevel = GameDataConfig.DefaultPlayerLevel;
private zint energy = -1;
private long nextEnergyAt = 0;
private string warehouseJson = "";
public Action<int> OnCurLevel;
public Action<int> OnEnergy;
public Action<long> OnNextEnergyAt;
public Action<string> OnWarehouseJson;
private string curLevelUn = "curLevelUn";

private string energyUn = "energyUn";

private string nextEnergyAtUn = "nextEnergyAtUn";

private string warehouseJsonUn = "warehouseJsonUn";

public int CurLevel
{
get { return curLevel; }
set{
if(curLevel == value)
return;
curLevel = value;
PlayerPrefs.SetInt(curLevelUn, curLevel);
if(OnCurLevel != null)
OnCurLevel(curLevel);
}
}
public void ClearCurLevel() { CurLevel = GameDataConfig.DefaultPlayerLevel; }

public int Energy
{
get { return energy; }
set{
if(energy == value)
return;
energy = value;
PlayerPrefs.SetInt(energyUn, energy);
if(OnEnergy != null)
OnEnergy(energy);
}
}
public void ClearEnergy() { Energy = -1; }

public long NextEnergyAt
{
get { return nextEnergyAt; }
set{
if(nextEnergyAt == value)
return;
nextEnergyAt = value;
PlayerPrefs.SetString(nextEnergyAtUn, nextEnergyAt.ToString());
if(OnNextEnergyAt != null)
OnNextEnergyAt(nextEnergyAt);
}
}
public void ClearNextEnergyAt() { NextEnergyAt = 0; }

public string WarehouseJson
{
get { return warehouseJson; }
set{
if(warehouseJson == value)
return;
warehouseJson = value;
PlayerPrefs.SetString(warehouseJsonUn, warehouseJson);
if(OnWarehouseJson != null)
OnWarehouseJson(warehouseJson);
}
}
public void ClearWarehouseJson() { WarehouseJson = ""; }


public void Load()
{
curLevel = PlayerPrefs.GetInt(curLevelUn, GameDataConfig.DefaultPlayerLevel);

energy = PlayerPrefs.GetInt(energyUn, -1);

string tmpnextEnergyAt = PlayerPrefs.GetString(nextEnergyAtUn, "");
nextEnergyAt = string.IsNullOrEmpty(tmpnextEnergyAt) ? 0 : long.Parse(tmpnextEnergyAt);

warehouseJson = PlayerPrefs.GetString(warehouseJsonUn, "");


}

public void Save()
{
PlayerPrefs.SetInt(curLevelUn, curLevel);
PlayerPrefs.SetInt(energyUn, energy);
PlayerPrefs.SetString(nextEnergyAtUn, nextEnergyAt.ToString());
PlayerPrefs.SetString(warehouseJsonUn, warehouseJson);
PlayerPrefs.Save();

}

public void DeleteAll()
{
PlayerPrefs.DeleteKey(curLevelUn);
PlayerPrefs.DeleteKey(energyUn);
PlayerPrefs.DeleteKey(nextEnergyAtUn);
PlayerPrefs.DeleteKey(warehouseJsonUn);
PlayerPrefs.Save();
Load();

}

public void ClearAllAction()
{
OnCurLevel = null;
OnEnergy = null;
OnNextEnergyAt = null;
OnWarehouseJson = null;

}

}

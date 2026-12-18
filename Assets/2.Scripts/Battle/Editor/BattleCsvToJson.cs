using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class BattleCsvToJson
{
    private const string Source = "Assets/8.Datas/CSV/";
    private const string Output = "Assets/8.Datas/Resources/Tables/";

    [Serializable]
    private sealed class TableFile<T> { public T[] Rows; }

    [MenuItem("Tools/Battle/CSV To JSON")]
    private static void ConvertTables()
    {
        var files = new Dictionary<string, string>();
        void Stage<T>(string name, T[] rows, Func<T, int> key)
        {
            if (rows.Length == 0 || rows.Select(key).Distinct().Count() != rows.Length)
                throw new InvalidDataException(name + ": missing rows or duplicate ID");
            files.Add(Output + name + ".json", JsonUtility.ToJson(new TableFile<T> { Rows = rows }, true));
        }

        var employees = Read<EmployeeTable.Row>("EmployeeTable");
        var skills = Read<SkillTable.Row>("SkillTable");
        var links = Read<EmployeeSkillTable.Row>("EmployeeSkillTable");
        var attributes = Read<AttributeTable.Row>("AttributeTable");
        foreach (var link in links)
            if (!skills.Any(s => s.ID == link.SkillID) || !employees.Any(e => e.Type == link.EmployeeType))
                throw new InvalidDataException($"EmployeeSkillTable: invalid reference ID {link.ID}");
        foreach (var skill in skills)
            if (skill.SPCost < 0 || (skill.EffectType == SkillEffect.Damage
                ? skill.HitCount < 1 || skill.TargetType == SkillTarget.Self
                : skill.TargetType != SkillTarget.Self || skill.BuffType != SkillBuff.DefenseUp || skill.BuffDuration < 1))
                throw new InvalidDataException($"SkillTable: invalid skill {skill.ID}");

        Stage("EmployeeTable", employees, r => r.CharacterID);
        Stage("SkillTable", skills, r => r.ID);
        Stage("EmployeeSkillTable", links, r => r.ID);
        Stage("AttributeTable", attributes, r => (int)r.Attribute);
        Stage("BattleConfigTable", Config(), r => r.ID);
        foreach (var file in files)
            File.WriteAllText(file.Key, file.Value, new UTF8Encoding(false));
        AssetDatabase.Refresh();
        Debug.Log("Battle CSV conversion complete.");
    }

    private static BattleConfigTable.Row[] Config()
    {
        // The supplied CSV contains only rates. Keep existing combat settings and other IDs.
        var rows = JsonUtility.FromJson<TableFile<BattleConfigTable.Row>>(
            File.ReadAllText(Output + "BattleConfigTable.json")).Rows;
        var config = rows.Single(row => row.ID == 1);
        var keys = new HashSet<string>(typeof(BattleConfigTable.Row).GetFields()
            .Where(f => f.Name.EndsWith("Rate", StringComparison.Ordinal)).Select(f => f.Name));
        foreach (var cells in Records("BattleConfigTable"))
        {
            string key = cells["Key"];
            float rate = float.Parse(cells["Value"], CultureInfo.InvariantCulture);
            if (!keys.Remove(key) || !(rate >= 0 && rate <= 1))
                throw new InvalidDataException("BattleConfigTable: " + key);
            typeof(BattleConfigTable.Row).GetField(key).SetValue(config, rate);
        }
        if (keys.Count != 0) throw new InvalidDataException("Missing rates: " + string.Join(", ", keys));
        return rows;
    }

    private static T[] Read<T>(string name) where T : new()
    {
        return Records(name).Select(cells =>
        {
            var row = new T();
            Populate(row, cells);
            return row;
        }).ToArray();
    }

    private static void Populate(object row, Dictionary<string, string> cells)
    {
        foreach (var field in row.GetType().GetFields())
        {
            var type = field.FieldType;
            if (type == typeof(EmployeeStat))
            {
                var stats = new EmployeeStat();
                Populate(stats, cells);
                field.SetValue(row, stats);
                continue;
            }
            string value = cells[field.Name];
            if (type.IsEnum)
            {
                object parsed = Enum.Parse(type, value);
                if (!Enum.IsDefined(type, parsed)) throw new InvalidDataException(field.Name + ": " + value);
                field.SetValue(row, parsed);
            }
            else field.SetValue(row, Convert.ChangeType(value, type, CultureInfo.InvariantCulture));
        }
    }

    private static IEnumerable<Dictionary<string, string>> Records(string name)
    {
        string csv = File.ReadAllText(Source + name + ".csv", new UTF8Encoding(false, true));
        string[] header = null;
        var fields = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i <= csv.Length; i++)
        {
            char ch = i == csv.Length ? '\n' : csv[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else quoted = !quoted;
            }
            else if (quoted || (ch != ',' && ch != '\r' && ch != '\n')) cell.Append(ch);
            else
            {
                fields.Add(cell.ToString());
                cell.Clear();
                if (ch == ',') continue;
                if (fields.Count == 1 && fields[0].Length == 0) { fields.Clear(); continue; }
                if (header == null) header = fields.ToArray();
                else
                {
                    if (fields.Count != header.Length) throw new InvalidDataException(name + ": column count");
                    var record = new Dictionary<string, string>();
                    for (int j = 0; j < header.Length; j++) record.Add(header[j], fields[j]);
                    yield return record;
                }
                fields.Clear();
            }
        }
        if (quoted) throw new InvalidDataException(name + ": unclosed quote");
    }
}

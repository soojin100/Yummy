using System;
using System.Collections.Generic;
using RainbowBridge;
using UnityEngine;
using UnityEngine.Scripting;

public sealed class TableManager : Singleton<TableManager>
{
    private Dictionary<Type, TableBase> _tables = new Dictionary<Type, TableBase>();

    [Preserve]
    private TableManager() { }

    public bool Initialize(params TableBase[] tables)
    {
        if (tables == null || tables.Length == 0)
        {
            Debug.LogError("초기화할 테이블이 없습니다.");
            return false;
        }

        var next = new Dictionary<Type, TableBase>();
        foreach (TableBase table in tables)
        {
            if (!Register(next, table))
                return false;
        }

        _tables = next;
        return true;
    }

    public bool RegisterTable(TableBase table)
    {
        return Register(_tables, table);
    }

    public bool EnsureTable<T>() where T : TableBase, new()
    {
        return _tables.ContainsKey(typeof(T)) || Register(_tables, new T());
    }

    private static bool Register(Dictionary<Type, TableBase> tables, TableBase table)
    {
        if (table == null)
        {
            Debug.LogError("등록할 테이블이 null입니다.");
            return false;
        }

        Type type = table.GetType();
        if (tables.ContainsKey(type))
        {
            Debug.LogError($"이미 등록된 테이블입니다. {type.Name}");
            return false;
        }

        if (!table.Load())
            return false;

        tables.Add(type, table);
        return true;
    }

    public T GetTable<T>() where T : TableBase
    {
        if (_tables.TryGetValue(typeof(T), out TableBase table))
            return (T)table;

        Debug.LogError($"등록되지 않은 테이블입니다. {typeof(T).Name}");
        return null;
    }

    public bool ReloadTable<T>() where T : TableBase
    {
        T table = GetTable<T>();
        return table != null && table.Load();
    }
}

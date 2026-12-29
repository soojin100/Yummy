using UnityEngine;

namespace Oisiku.Boxes
{
    [System.Serializable]
    internal sealed class FurnitureTable
    {
        [System.Serializable]
        internal sealed class Row
        {
            public int ID,Price,RequiredReputation;
            public string Name,Prefab,Icon,Description;
            public GameObject Model=>Resources.Load<GameObject>(Prefab);
        }
        public Row[] Rows;
        static FurnitureTable data;
        internal static FurnitureTable Data
        {
            get
            {
                if(data!=null) return data;
                var file=Resources.Load<TextAsset>("Tables/FurnitureTable");
                var table=JsonUtility.FromJson<FurnitureTable>(file.text);
                System.Array.Sort(table.Rows,(a,b)=>a.ID.CompareTo(b.ID));
                for(int i=0;i<table.Rows.Length;i++)
                {
                    var row=table.Rows[i];
                    if(row.ID!=i || row.Price<=0 || string.IsNullOrEmpty(row.Prefab))
                        throw new System.InvalidOperationException("FurnitureTable ID / Price / Prefab "+i);
                }
                return data=table;
            }
        }
    }
}

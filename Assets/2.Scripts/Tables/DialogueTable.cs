using System;
using System.Linq;
using System.Collections.Generic;

namespace RainbowBridge
{
    // 대화 데이터 테이블. GameData.xlsx 의 DialogueTable 시트에서 생성된
    // Assets/Resources/Tables/DialogueTable.json 을 읽는다.
    public sealed class DialogueTable : TableBase<DialogueTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public string id;
            public string group;
            public int order;
            public string speaker;
            public string line;
            public string emotion;
            public string next;
        }

        protected override string RelativePath => "DialogueTable";
        protected override string GetKey(Row row) => row.id;

        // group 의 대사를 order 순으로 반환
        public Row[] GetConversation(string group) =>
            Rows.Where(r => r.group == group).OrderBy(r => r.order).ToArray();
    }
}

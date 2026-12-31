using System;

namespace Oisiku
{
    // 추가: PriceTablet/BoxBarUI 등의 하드코딩 한글 UI 문자열을 key→text로 테이블화.
    public sealed class UITextTable : TableBase<UITextTable.Row>
    {
        [Serializable]
        public sealed class Row
        {
            public string key;
            public string text;
        }

        protected override string RelativePath => "UITextTable";
        protected override string GetKey(Row row) => row.key;

        // 키가 없거나 테이블 미초기화 시 키 자체를 반환해 화면이 깨지지 않게 한다.
        public string Get(string key)
        {
            var row = GetData(key);
            return row != null ? row.text : key;
        }
    }
}

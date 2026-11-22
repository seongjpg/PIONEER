// 역할: 월드별 테마 색(main 강조, bg 배경, deep 숫자·글자)을 담는다 (명세 7장). Create → Pioneer → World Theme Set
// 의존: 없음
// 비고: 기본값은 명세 7장의 7개 색이고 Inspector에서 바꿀 수 있다. 월드와는 카드 번호(월드 이름의 숫자)로 연결한다.
//       번호가 테마 수를 넘으면 처음으로 돌아간다 (W_008 → 1번 테마). 인게임에는 아직 쓰지 않는다 (사용자 결정 2026-11-14).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pioneer.UI
{
    // 테마 하나
    [Serializable]
    public struct WorldTheme
    {
        [SerializeField] private string _name;
        [SerializeField] private Color _main;
        [SerializeField] private Color _background;
        [SerializeField] private Color _deep;

        public WorldTheme(string name, Color main, Color background, Color deep)
        {
            _name = name;
            _main = main;
            _background = background;
            _deep = deep;
        }

        public string Name => _name;
        public Color Main => _main;
        public Color Background => _background;
        public Color Deep => _deep;
    }

    // 월드 테마 목록
    [CreateAssetMenu(menuName = "Pioneer/World Theme Set")]
    public class WorldThemeSet : ScriptableObject
    {
        [SerializeField] private List<WorldTheme> _themes = new List<WorldTheme>
        {
            new WorldTheme("하늘", Hex(0x4a9fc4), Hex(0xe1eef6), Hex(0x24566e)),
            new WorldTheme("민트", Hex(0x3aa88a), Hex(0xdef2eb), Hex(0x1d5e4b)),
            new WorldTheme("라임", Hex(0x7fa83a), Hex(0xebf2dc), Hex(0x4a6420)),
            new WorldTheme("바이올렛", Hex(0x8a72d6), Hex(0xebe6f8), Hex(0x463a80)),
            new WorldTheme("로즈", Hex(0xd0607e), Hex(0xf7e3e8), Hex(0x7a2f43)),
            new WorldTheme("마젠타", Hex(0xb45cc0), Hex(0xf3e3f5), Hex(0x66306e)),
            new WorldTheme("그래파이트", Hex(0x6b7c8f), Hex(0xe2e6eb), Hex(0x2f3e4a)),
        };

        public int Count => _themes != null ? _themes.Count : 0;

        // 월드 번호(1부터)의 테마를 찾는다. 테마가 없으면 false
        public bool TryGet(int worldNumber, out WorldTheme theme)
        {
            theme = default;
            int count = Count;
            if (count == 0) return false;
            int index = ((worldNumber - 1) % count + count) % count;
            theme = _themes[index];
            return true;
        }

        private static Color Hex(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);
        }
    }
}

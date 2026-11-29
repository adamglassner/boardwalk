"""Builds BoardHawk's icon fonts from Microsoft's Fluent UI System Icons (MIT).

Each icon is placed at the code point the app already uses (the old Segoe MDL2 codes), so the app only switches
font families. Output: src/BoardHawk/Assets/Fonts/BoardHawkIcons-{Regular,Filled}.ttf

    python tools/make_icon_font.py <path to fluentui-system-icons/fonts>
"""
import json, sys
from fontTools import subset
from fontTools.ttLib import TTFont

ICONS = {  # code point used in the app -> Fluent icon name
    0xE706: 'weather_sunny', 0xE708: 'weather_moon', 0xE70B: 'note', 0xE70D: 'chevron_down', 0xE70F: 'edit',
    0xE710: 'add', 0xE711: 'dismiss', 0xE712: 'more_horizontal', 0xE713: 'settings', 0xE71B: 'link',
    0xE721: 'search', 0xE723: 'attach', 0xE72A: 'arrow_right', 0xE72B: 'arrow_left', 0xE72E: 'lock_closed',
    0xE73A: 'checkbox_checked', 0xE73E: 'checkmark', 0xE74A: 'arrow_up', 0xE74B: 'arrow_down', 0xE74D: 'delete',
    0xE753: 'cloud', 0xE769: 'pause', 0xE76B: 'chevron_left', 0xE76C: 'chevron_right', 0xE77F: 'clipboard_paste',
    0xE783: 'error_circle', 0xE787: 'calendar_ltr', 0xE790: 'color', 0xE7A6: 'arrow_redo', 0xE7A7: 'arrow_undo',
    0xE7B8: 'archive', 0xE7BA: 'warning', 0xE7C1: 'flag', 0xE7F8: 'desktop', 0xE895: 'arrow_sync',
    0xE896: 'arrow_download', 0xE8A5: 'document_text', 0xE8A7: 'open', 0xE8A9: 'board', 0xE8AB: 'branch_fork',
    0xE8AC: 'rename', 0xE8B5: 'arrow_import', 0xE8B7: 'folder_open', 0xE8C8: 'copy', 0xE8C9: 'important',
    0xE8CB: 'arrow_sort', 0xE8D7: 'key', 0xE8DE: 'arrow_move', 0xE8EC: 'tag', 0xE8EE: 'arrow_repeat_all',
    0xE8EF: 'number_symbol', 0xE8F1: 'grid', 0xE8FA: 'person_add', 0xE8FD: 'task_list_ltr', 0xE946: 'info',
    0xE968: 'server', 0xE9CE: 'question_circle', 0xE9D2: 'data_trending', 0xEA39: 'dismiss_circle',
    0xEDE1: 'share',
}

def build(src_dir, style, family):
    names = json.load(open(f'{src_dir}/FluentSystemIcons-{style}.json'))
    font = TTFont(f'{src_dir}/FluentSystemIcons-{style}.ttf')
    cmap = font.getBestCmap()
    chosen = {}
    for cp, name in ICONS.items():
        for size in (20, 24, 16, 28):
            key = f'ic_fluent_{name}_{size}_{style.lower()}'
            if key in names:
                chosen[cp] = cmap[names[key]]
                break
        else:
            sys.exit(f'missing icon: {name} ({style})')
    glyphs = sorted(set(chosen.values()))
    opts = subset.Options()
    opts.glyph_names = True
    opts.notdef_outline = True
    opts.name_IDs = ['*']
    opts.layout_features = []
    sub = subset.Subsetter(opts)
    sub.populate(glyphs=glyphs)
    sub.subset(font)
    # New cmap: our code points -> the Fluent glyphs
    from fontTools.ttLib.tables._c_m_a_p import cmap_format_4
    table = cmap_format_4(4)
    table.platformID, table.platEncID, table.language = 3, 1, 0
    table.cmap = chosen
    font['cmap'].tables = [table]
    for rec in font['name'].names:
        if rec.nameID in (1, 16):
            rec.string = family
        elif rec.nameID == 4:
            rec.string = family
        elif rec.nameID == 6:
            rec.string = family.replace(' ', '')
        elif rec.nameID in (2, 17):
            rec.string = 'Regular'
    out = f'src/BoardHawk/Assets/Fonts/BoardHawkIcons-{style}.ttf'
    font.save(out)
    print(out, len(chosen), 'icons')

src = sys.argv[1]
build(src, 'Regular', 'BoardHawk Icons')
build(src, 'Filled', 'BoardHawk Icons Filled')

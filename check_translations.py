import xml.etree.ElementTree as ET
import os

base = 'CrusaderWars/client/Strings.resx'
cultures = ['de','es','fr','ja','ko','pl','pt','ru','tr','zh-CN']

tree = ET.parse(base)
root = tree.getroot()
base_keys = set()
for data in root.findall('.//data'):
    name = data.get('name')
    if name:
        base_keys.add(name)

print(f'Base keys: {len(base_keys)}')

for c in cultures:
    file = f'CrusaderWars/client/Strings.{c}.resx'
    if os.path.exists(file):
        tree = ET.parse(file)
        root = tree.getroot()
        c_keys = set()
        for data in root.findall('.//data'):
            name = data.get('name')
            if name:
                c_keys.add(name)
        missing = base_keys - c_keys
        print(f'{c}: {len(c_keys)} keys, missing: {len(missing)}')
        if missing:
            for m in sorted(missing)[:5]:
                print(f'  {m}')
            if len(missing) > 5:
                print(f'  ... and {len(missing)-5} more')
    else:
        print(f'{c}: FILE NOT FOUND')

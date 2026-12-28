path = r'CrusaderWars\twbattle\BattleFile.cs'
with open(path, 'r', encoding='utf-8') as f:
    lines = f.readlines()

# Find the line with ApplyAmbushFlankSplit that still remains
for i, line in enumerate(lines):
    if 'ApplyAmbushFlankSplit' in line:
        print(f'Line {i+1}: {line.rstrip()}')
        # Check if this is in AddGeneralUnit (context around it)
        if i > 0 and 'numberOfSoldiers' in lines[i-1]:
            print('  -> This is the one in AddGeneralUnit')

print(f'Total lines: {len(lines)}')

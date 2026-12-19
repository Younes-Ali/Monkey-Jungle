import re, glob, os, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SCENES = os.path.join(ROOT, 'Assets', 'Scenes')

def guid_of(name):
    for p in glob.glob(os.path.join(ROOT, 'Assets', '**', name + '.cs.meta'), recursive=True):
        return re.search(r'guid: (\w+)', open(p, encoding='utf-8').read()).group(1)
    return None

G = {n: guid_of(n) for n in ['LevelManager', 'DoorUnlock', 'HealthSystem', 'MonkeyController', 'DebugHUD', 'MenuController']}

def parse(path):
    s = open(path, encoding='utf-8').read()
    objs = {}
    for d in s.split('--- !u!')[1:]:
        m = re.match(r'(\d+) &(-?\d+)\n(.*)', d, re.S)
        if m:
            objs[m.group(2)] = (m.group(1), m.group(3))
    return objs

def name_of(objs, go_id):
    b = objs.get(go_id, ('', ''))[1]
    m = re.search(r'm_Name: (.*)', b)
    return m.group(1).strip() if m else '?'

def refname(objs, ref):
    m = re.search(r'fileID: (-?\d+)', ref or '')
    if not m: return None
    return name_of(objs, m.group(1))

if __name__ == '__main__':
    for sn in sys.argv[1:] or ['Level01', 'Level02', 'Level03', 'Level04', 'Level05', 'PuzzleRoom']:
        p = os.path.join(SCENES, sn + '.unity')
        objs = parse(p)
        print('=====', sn)
        for fid, (cid, body) in objs.items():
            if cid != '114': continue
            mg = re.search(r'm_Script: \{fileID: \d+, guid: (\w+)', body)
            if not mg: continue
            g = mg.group(1)
            nm = name_of(objs, re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body).group(1))
            if g == G['LevelManager']:
                fields = {}
                for k in ['levelName', 'nextSceneName', 'mainMenuSceneName', 'autoLoadNext', 'completionDelay', 'bonusPointsPerStar']:
                    m = re.search(k + r': (.*)', body)
                    fields[k] = m.group(1).strip() if m else None
                print('  LevelManager on', nm, fields)
            if g == G['DoorUnlock']:
                fields = {}
                for k in ['requiredBananas', 'requiredKeyId', 'consumeKey', 'isLevelExit', 'loadSceneName', 'enterDelay']:
                    m = re.search(k + r': (.*)', body)
                    fields[k] = m.group(1).strip() if m else None
                print('  DoorUnlock on', nm, fields)
            if g == G['HealthSystem']:
                fields = {}
                for k in ['maxHealth', 'startingLives', 'respawnDelay', 'killY']:
                    m = re.search(k + r': (.*)', body)
                    fields[k] = m.group(1).strip() if m else None
                print('  HealthSystem on', nm, fields)
            if g == G['MenuController']:
                m = re.search(r'pauseMode: (\d)', body)
                print('  MenuController on', nm, 'pauseMode', m.group(1) if m else None)

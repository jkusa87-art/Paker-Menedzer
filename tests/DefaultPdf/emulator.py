"""Disposable API35 emulator only: inspect/tap system UI, never reset defaults via ADB."""
import re, subprocess, sys, time, xml.etree.ElementTree as ET

MANAGER = 'io.github.jkusa87art.pakermenedzer'
READER = 'io.github.jkusa87art.pakerreader'
COMPETITOR = 'test.paker.ps012'

def adb(*args):
    try:
        return subprocess.check_output(['adb', *args], text=True, stderr=subprocess.STDOUT, timeout=120)
    except subprocess.CalledProcessError as e:
        print(f'ADB command failed: {e.cmd!r}\n{e.output}', flush=True)
        raise

def shell(*args):
    return adb('shell', *args)

def dump():
    shell('uiautomator', 'dump', '/sdcard/ps012-window.xml')
    return ET.fromstring(shell('cat', '/sdcard/ps012-window.xml'))

def node_match(n, label):
    return n.get('text', '').strip().casefold() == label.casefold()

def click_node(n):
    a,b,c,d = map(int, re.findall(r'\d+', n.get('bounds', '')))
    shell('input', 'tap', str((a+c)//2), str((b+d)//2))

def wait_node(check, desc, timeout=90):
    end=time.monotonic()+timeout
    while time.monotonic()<end:
        try:
            root=dump()
            for n in root.iter('node'):
                if check(n): return n
        except (subprocess.CalledProcessError, ET.ParseError): pass
        time.sleep(1)
    raise AssertionError('Did not find '+desc)

def tap(label, timeout=90):
    click_node(wait_node(lambda n:node_match(n,label),label,timeout))

def start_manager():
    # Existing main launcher, no private/debug Activity or synthetic production entrypoint.
    # Avoid injecting random launcher events. Start the regular exported
    # launcher Activity via the official MAIN/LAUNCHER intent, then require
    # the actual Manager process and search control in the foreground.
    resolved = shell('cmd','package','resolve-activity','--brief','-a','android.intent.action.MAIN','-c','android.intent.category.LAUNCHER',MANAGER)
    print('Resolved Manager launcher:', resolved, flush=True)
    components = [line.strip() for line in resolved.splitlines() if line.strip().startswith(MANAGER+'/')]
    if len(components) != 1:
        raise AssertionError('Expected exactly one installed Manager launcher activity')
    print(shell('am','start','-W','-a','android.intent.action.MAIN','-c','android.intent.category.LAUNCHER','-n',components[0]), flush=True)
    current(MANAGER)
    wait_node(lambda n:n.get('package')==MANAGER and n.get('class')=='android.widget.EditText','Manager search')

def search_reader():
    click_node(wait_node(lambda n:n.get('class')=='android.widget.EditText','search'))
    shell('input','text','PDF%sReader')
    shell('input','keyevent','4') # dismiss keyboard
    for _ in range(5):
        try:
            tap('Set as default',timeout=6); return
        except AssertionError: shell('input','swipe','500','1500','500','500','500')
    tap('Set as default')

def sample():
    tap('Set as default')
    tap('Open sample PDF')

def current(pkg):
    end=time.monotonic()+30
    while time.monotonic()<end:
        output=shell('dumpsys','activity','activities')
        if any(pkg in line for line in output.splitlines() if 'ResumedActivity' in line or 'topResumedActivity' in line): return
        time.sleep(1)
    raise AssertionError('Expected foreground activity: '+pkg)

try:
    # KEYCODE_MENU (82) opens the AOSP home-settings popup; it is not an
    # unlock action. Wake the disposable test display without injecting MENU.
    # Do not change preferred activities or grant permissions via ADB.
    if shell('getprop','sys.boot_completed').strip() != '1':
        raise AssertionError('Emulator framework has not completed boot')
    shell('input','keyevent','KEYCODE_WAKEUP')
    shell('input','keyevent','KEYCODE_HOME')
    time.sleep(2)
    for fixture in sys.argv[1:4]:
        result = adb('install',fixture)
        print(result, flush=True)
        if 'Success' not in result:
            raise AssertionError('Fixture installation did not report success')
    for pkg in (MANAGER, READER, COMPETITOR):
        installed = shell('pm','path',pkg)
        if not installed.startswith('package:'):
            raise AssertionError('Missing installed fixture: '+pkg)
    # A launcher-specific workspace ID is not a precondition for starting an
    # installed app. Launch its normal exported MAIN Activity explicitly and
    # require the real Manager foreground + search UI before any assertions.
    # A launcher ANR or app startup error still fails the test.
    print('Fixtures installed; launching Manager MAIN/LAUNCHER',flush=True)
    start_manager(); search_reader()
    tap('Later'); current(MANAGER) # skip without launching or setting anything
    sample()
    wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'competing handler')
    shell('input','keyevent','4'); current(MANAGER) # cancel native resolver
    sample(); tap('PDF Reader by Paker'); tap('Just once');
    current(READER); wait_node(lambda n:node_match(n,'/ 1'),'PDF Reader rendered one page',timeout=90)
    print('PASS: native resolver cancel and Reader Just once rendered one page', flush=True)
    start_manager(); sample(); tap('PS012 PDF competitor')
    # AOSP can directly open an alternative handler once when the previously
    # used app is highlighted. That is NOT an Always selection. Require an
    # actual enabled native Always button, reopening the sample if the
    # competitor was launched by the first tap.
    always = lambda n: node_match(n,'Always') and n.get('enabled')=='true' and n.get('package') in ('android','com.android.intentresolver')
    opened = lambda n: n.get('package')==COMPETITOR and node_match(n,'PDF_READ_OK')
    outcome = wait_node(lambda n: always(n) or opened(n),'native Always or one-time competitor read')
    if opened(outcome):
        current(COMPETITOR)
        print('Competitor opened once by alternative choice; require explicit Always on next invocation', flush=True)
        start_manager(); sample()
        wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'competitor offered again by native resolver')
        outcome = wait_node(always,'explicit enabled native Always for last-used competitor')
    click_node(outcome)
    current(COMPETITOR); wait_node(opened,'actual synthetic PDF and read-only content grant after Always')
    start_manager(); sample()
    current(COMPETITOR); wait_node(lambda n:node_match(n,'PDF_READ_OK'),'existing default preserved')
    print('PASS: skip, native resolver cancel, actual Reader one-page render, explicit Always selection, existing competing default, read-only PDF grant')
except Exception:
    print(shell('dumpsys','activity','activities'))
    print(shell('logcat','-d','-s','AndroidRuntime','ActivityManager'))
    try: print(ET.tostring(dump(),encoding='unicode'))
    except Exception: pass
    raise

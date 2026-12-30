"""Disposable API35 emulator only: inspect/tap system UI, never reset defaults via ADB."""
import re, subprocess, sys, time, xml.etree.ElementTree as ET

MANAGER = 'io.github.jkusa87art.pakermenedzer'
READER = 'io.github.jkusa87art.pakerreader'
EDITOR = 'io.github.jkusa87art.pakereditor'
ARCHIVER = 'io.github.jkusa87art.paker'
SCENARIO = sys.argv[4]
ARCHIVE = SCENARIO.startswith(('zip-', 'rar-'))
FORMAT = SCENARIO.split('-')[0].upper() if ARCHIVE else 'PDF'
FRESH = SCENARIO in ('fresh-install','zip-fresh-install')
UPGRADE = SCENARIO in ('competitor-update','zip-competitor-update','rar-competitor-update')
TARGET = ARCHIVER if ARCHIVE else EDITOR if SCENARIO == 'editor-once' else READER
TARGET_LABEL = 'Paker' if ARCHIVE else 'PDF Editor' if TARGET == EDITOR else 'PDF Reader'
TARGET_NAME = TARGET_LABEL + ' by Paker'
COMPETITOR_LABEL = 'PS012 archive competitor' if ARCHIVE else 'PS012 PDF competitor'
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
    # Android UI text uses non-breaking spaces in branded app names.
    return ' '.join(n.get('text', '').split()).casefold() == ' '.join(label.split()).casefold()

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
    # A system Quickstep launcher ANR can cover the resumed Manager Activity on
    # a disposable emulator (observed in run 50929615041). Never dismiss an
    # application-under-test ANR. Permit one explicit Close app click only for
    # the exact system-owned launcher ANR title, then still require Manager UI.
    def search_or_launcher(n):
        return ((n.get('package')==MANAGER and n.get('class')=='android.widget.EditText')
                or (n.get('package')=='android' and node_match(n,"Quickstep isn't responding")))
    n=wait_node(search_or_launcher,'Manager search or exact Quickstep system ANR')
    if n.get('package')=='android':
        close=wait_node(lambda n:enabled_label(n,'Close app',{'android'}),'Quickstep system ANR Close app action')
        click_node(close)
        print('Closed only the system Quickstep launcher ANR on disposable AOSP test emulator',flush=True)
        current(MANAGER)
        wait_node(lambda n:n.get('package')==MANAGER and n.get('class')=='android.widget.EditText','actual Manager search after closing launcher ANR')
    elif n.get('package')!=MANAGER:
        raise AssertionError('Expected Manager search')

def filter_reader():
    search=wait_node(lambda n:n.get('package')==MANAGER and n.get('class')=='android.widget.EditText','search')
    if search.get('text','').strip() != TARGET_LABEL:
        click_node(search)
        shell('input','text',TARGET_LABEL.replace(' ','%s'))
        shell('input','keyevent','4') # dismiss keyboard
    wait_node(lambda n:n.get('package')==MANAGER and node_match(n,TARGET_NAME),'filtered file-handler card')

def enabled_label(n, label, packages):
    return node_match(n,label) and n.get('package') in packages and n.get('enabled')=='true' and n.get('bounds')!='[0,0][0,0]'

def card_action(label):
    # Require the action on the filtered handler card, not Manager self-update,
    # an unrelated app or an independently developed security-beta card.
    end=time.monotonic()+120
    while time.monotonic()<end:
        root=dump()
        parents={child:parent for parent in root.iter() for child in parent}
        for title in root.iter('node'):
            if title.get('package')!=MANAGER or not node_match(title,TARGET_NAME):
                continue
            parent=parents.get(title)
            while parent is not None:
                # The actual catalogue card is a clickable LinearLayout.
                # A promotional footer may have an identical title; never
                # climb out of its clickable container into the entire screen.
                if parent.get('clickable')=='true':
                    if parent.get('class')=='android.widget.LinearLayout':
                        hits=[n for n in parent.iter('node') if n.get('class')=='android.widget.Button' and enabled_label(n,label,{MANAGER})]
                        if len(hits)==1:
                            click_node(hits[0]); return
                    break
                parent=parents.get(parent)
        shell('input','swipe','500','1500','500','500','500')
        time.sleep(1)
    raise AssertionError('Did not find enabled file-handler card action '+label)

def search_reader():
    filter_reader()
    card_action('Set as default')

def sample():
    tap('Set as default')
    if ARCHIVE:
        tap('Open sample '+FORMAT)  # format choice
        wait_node(lambda n:n.get('package')==MANAGER and node_match(n,'Settings') and n.get('class')=='android.widget.Button',
            'specific sample guidance with Settings action')
    tap('Open sample '+FORMAT)  # localized guidance / launch

INSTALLERS = {'com.android.packageinstaller','com.google.android.packageinstaller',
              'com.android.permissioncontroller','com.google.android.permissioncontroller'}
SETTINGS = {'com.android.settings'}

def system_tap(label, pkgs, timeout=150):
    click_node(wait_node(lambda n:enabled_label(n,label,pkgs),'system '+label,timeout))

def target_version():
    try:
        paths=shell('pm','path',TARGET).strip()
    except subprocess.CalledProcessError:
        return None
    if not paths.startswith('package:'): return None
    result=re.search(r'^\s*versionCode=(\d+)\b',shell('dumpsys','package',TARGET),flags=re.M)
    if not result: raise AssertionError('Installed target without versionCode')
    return int(result.group(1))

def wait_version(check, desc, timeout=180):
    end=time.monotonic()+timeout
    while time.monotonic()<end:
        value=target_version()
        if check(value): return value
        time.sleep(2)
    raise AssertionError('Target version assertion failed: '+desc)

def allow_manager_source():
    # The disposable emulator's actual Settings switch and user-facing
    # explanation are used. No appops/pm grant/reset/preferred activity shell.
    system_tap('OK',{MANAGER})
    current('com.android.settings')
    wait_node(lambda n:n.get('package')=='com.android.settings' and
        'install unknown apps' in n.get('text','').casefold(),'unknown-app source settings')
    wait_node(lambda n:n.get('package')=='com.android.settings' and
        node_match(n,'Paker Manager'),'correct install-source app')
    # API35 AOSP implements this as a checkable Compose View, not a
    # Switch widget. Require the exact labelled, enabled, checkable row.
    def source_row(n):
        return (n.get('package')=='com.android.settings' and
            n.get('enabled')=='true' and n.get('checkable')=='true' and
            n.get('clickable')=='true' and
            any(node_match(child,'Allow from this source') for child in n.iter('node')))
    switch=wait_node(source_row,'labelled install-source consent control')
    if switch.get('checked')!='true':
        click_node(switch)
    wait_node(lambda n:source_row(n) and n.get('checked')=='true',
        'explicitly enabled install-source consent')
    shell('input','keyevent','4')
    current(MANAGER)
    print('Explicit install-source consent through Android Settings', flush=True)

def installer_action(n, fresh):
    labels=('Install',) if fresh else ('Update','Install')
    return any(enabled_label(n,label,INSTALLERS) for label in labels)

def confirm_install(fresh):
    click_node(wait_node(lambda n:installer_action(n,fresh),'actual system installer confirmation',timeout=240))

def begin_install(label, fresh):
    filter_reader()
    card_action(label)
    # First attempt on a pristine Manager must ask for unknown-app-source
    # consent. If already enabled (or returning for retry), require the
    # real installer confirmation, never assume a tap completed installation.
    decision=wait_node(lambda n:enabled_label(n,'OK',{MANAGER}) or
        installer_action(n,fresh),
        'Manager permission instruction or actual installer confirmation',timeout=240)
    if decision.get('package')==MANAGER:
        allow_manager_source()
        card_action(label)
        wait_node(lambda n:installer_action(n,fresh),
            'actual installer confirmation after consent',timeout=240)
    print('Actual system installer confirmation displayed for '+TARGET_NAME,flush=True)

def installer_return():
    # Package Installer can either close a completed session or present Done.
    end=time.monotonic()+180
    while time.monotonic()<end:
        root=dump()
        for n in root.iter('node'):
            if enabled_label(n,'Done',INSTALLERS):
                click_node(n); current(MANAGER); return
        if any(n.get('package')==MANAGER for n in root.iter('node')):
            current(MANAGER); return
        time.sleep(2)
    raise AssertionError('Installer did not return to Manager')

def assert_no_association_prompt(duration=10):
    end=time.monotonic()+duration
    while time.monotonic()<end:
        root=dump()
        if any(n.get('package')==MANAGER and any(node_match(n,'Open sample '+fmt) for fmt in ('PDF','ZIP','RAR')) for n in root.iter('node')):
            raise AssertionError('Unexpected automatic file-association guidance after cancelled/update install')
        time.sleep(1)

def assert_reader_render():
    # The pinned production Reader can offer an update if another stable
    # release lands mid-CI. If its real version modal is shown, exercise
    # the user's ordinary Later button, then insist on the actual PDF.
    end=time.monotonic()+120
    dismissed=False
    while time.monotonic()<end:
        root=dump()
        nodes=[n for n in root.iter('node') if n.get('package')==READER]
        for dialog in (n for n in nodes if n.get('class')=='android.app.Dialog'):
            children=list(dialog.iter('node'))
            update_title=any(re.fullmatch(r'New version: \d+(?:\.\d+)+',n.get('text',''))
                for n in children)
            update_message=any(n.get('text','').startswith('You have version ')
                and 'ready to download' in n.get('text','') for n in children)
            later=[n for n in children if enabled_label(n,'Later',{READER}) and n.get('clickable')=='true']
            if update_title and update_message and len(later)==1 and not dismissed:
                click_node(later[0])
                dismissed=True
                print('Deferred Reader own newer-release dialog via its Later button',flush=True)
                break
        else:
            title=any('Paker-example.pdf' in n.get('text','') for n in nodes)
            count=any(node_match(n,'/ 1') for n in nodes)
            if title and count:
                current(READER)
                return
        time.sleep(1)
    raise AssertionError('Did not find actual sample filename and rendered one-page state in PDF Reader')

def assert_archive_listing():
    """Only dismiss a specifically identified Paker built-in update notice."""
    end=time.monotonic()+120
    dismissed=False
    while time.monotonic()<end:
        nodes=[n for n in dump().iter('node') if n.get('package')==ARCHIVER]
        if (any(re.fullmatch(r'New version of Paker: \d+(?:\.\d+)+',n.get('text','')) for n in nodes)
            and any(n.get('text','').startswith('You have version ') for n in nodes)):
            later=[n for n in nodes if enabled_label(n,'Later',{ARCHIVER}) and n.get('clickable')=='true']
            if len(later)==1 and not dismissed:
                click_node(later[0]); dismissed=True
                print('Deferred Paker own newer-release dialog through its Later button',flush=True)
                time.sleep(1); continue
        filename=any('Paker-example.'+FORMAT.lower() in n.get('text','') for n in nodes)
        entry=any(node_match(n,'paker-sample.txt') for n in nodes)
        if filename and entry:
            current(ARCHIVER); return
        time.sleep(1)
    raise AssertionError('Expected actual Paker archive filename and listed paker-sample.txt')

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
    scenario = sys.argv[4]
    if scenario not in ('reader-once','competitor-update','fresh-install','editor-once','zip-once','rar-once','zip-competitor-update','rar-competitor-update','zip-fresh-install'):
        raise AssertionError('Unknown scenario: '+scenario)
    print('Independent clean-emulator scenario:',scenario,flush=True)
    # The fresh-install case deliberately keeps Reader absent until the
    # production Manager installer confirms success through ordinary UI.
    fixtures = [sys.argv[1], sys.argv[3]]
    if not FRESH: fixtures.append(sys.argv[2])
    for fixture in fixtures:
        result = adb('install',fixture)
        print(result, flush=True)
        if 'Success' not in result:
            raise AssertionError('Fixture installation did not report success')
    for pkg in (MANAGER, COMPETITOR) if FRESH else (MANAGER, TARGET, COMPETITOR):
        installed = shell('pm','path',pkg)
        if not installed.startswith('package:'):
            raise AssertionError('Missing installed fixture: '+pkg)
    # A launcher-specific workspace ID is not a precondition for starting an
    # installed app. Launch its normal exported MAIN Activity explicitly and
    # require the real Manager foreground + search UI before any assertions.
    # A launcher ANR or app startup error still fails the test.
    print('Fixtures installed; launching Manager MAIN/LAUNCHER',flush=True)
    start_manager()
    always = lambda n: enabled_label(n,'Always',{'android','com.android.intentresolver'})
    opened = lambda n: n.get('package')==COMPETITOR and node_match(n,'PDF_READ_OK')

    if ARCHIVE and FRESH:
        assert target_version() is None, 'Paker must be absent before fresh install'
        begin_install('Install', True)
        system_tap('Cancel', INSTALLERS)
        installer_return()
        assert target_version() is None, 'Cancelled system installer must not install Paker'
        assert_no_association_prompt()
        print('PASS: actual Manager archive installer cancellation preserved absent package, no guidance', flush=True)
        begin_install('Install', True)
        confirm_install(True)
        wait_version(lambda v:v is not None and v>=10819,'fresh stable Paker installed')
        installer_return()
        # Real successful fresh install offers both narrow verified MIME choices.
        wait_node(lambda n:enabled_label(n,'Open sample ZIP',{MANAGER}), 'fresh ZIP association choice')
        wait_node(lambda n:enabled_label(n,'Open sample RAR',{MANAGER}), 'fresh RAR association choice')
        tap('Later'); current(MANAGER)
        filter_reader()
        sample()
        wait_node(lambda n:node_match(n,COMPETITOR_LABEL),'competing archive resolver after optional skip')
        shell('input','keyevent','4'); current(MANAGER)
        print('PASS: real archive fresh install callback, Later, native resolver remained available',flush=True)

    elif ARCHIVE:
        if UPGRADE:
            assert target_version()==10818, 'Pinned older Paker versionCode 10818 required for actual upgrade'
        # The card offers separate ZIP and RAR sample actions. Cancel before
        # launch, then cancel the actual Android resolver.
        search_reader(); tap('Later'); current(MANAGER)
        sample()
        wait_node(lambda n:node_match(n,COMPETITOR_LABEL),'competing archive handler')
        shell('input','keyevent','4'); current(MANAGER)
        sample()
        # Real test fixture or real signed Paker, not an explicit launch.
        wait_node(lambda n:node_match(n,'Paker'),'archive handler offered by resolver')
        if scenario.endswith('-once'):
            tap('Paker'); tap('Just once'); current(ARCHIVER)
            assert_archive_listing()
            print('PASS: native archive resolver cancel and Paker Just once listed file content for '+FORMAT,flush=True)
            # Paker may already hold the archive, but Android must still
            # offer the native resolver after its explicit Just once choice.
            start_manager(); sample()
            wait_node(lambda n:node_match(n,COMPETITOR_LABEL),'resolver still available after archive Just once')
            shell('input','keyevent','4'); current(MANAGER)
            print('PASS: archive Just once did not establish a default',flush=True)
        else:
            tap(COMPETITOR_LABEL); click_node(wait_node(always,'explicit enabled native Always'))
            current(COMPETITOR)
            archive_ok=lambda n:n.get('package')==COMPETITOR and node_match(n,FORMAT+'_READ_OK')
            wait_node(archive_ok,'actual fixed archive SHA and read-only content grant')
            start_manager(); sample(); current(COMPETITOR)
            wait_node(archive_ok,'existing competing archive default preserved')
            print('PASS: explicit native Always and subsequent ordinary VIEW preserved competing '+FORMAT+' handler and exact read-only content',flush=True)
            if UPGRADE:
                previous=target_version()
                start_manager()
                begin_install('Update',False)
                confirm_install(False)
                upgraded=wait_version(lambda v:v is not None and v>previous,'actual Paker upgrade versionCode')
                installer_return(); assert_no_association_prompt()
                print('Actual Paker package upgrade:',previous,'->',upgraded,flush=True)
                filter_reader()
                sample()
                current(COMPETITOR); wait_node(archive_ok,'existing competing archive default preserved after actual Paker update')
                print('PASS: Manager actual Paker update did not prompt or overwrite existing competing '+FORMAT+' default',flush=True)

    elif scenario=='fresh-install':
        assert target_version() is None, 'Reader must be absent before fresh install'
        begin_install('Install',True)
        system_tap('Cancel',INSTALLERS)
        installer_return()
        assert target_version() is None, 'Cancelled system installer must not install Reader'
        assert_no_association_prompt()
        print('PASS: actual Manager installer cancel preserved absent package, no guidance',flush=True)
        begin_install('Install',True)
        confirm_install(True)
        wait_version(lambda v:v is not None and v>=1111,'fresh stable PDF Reader installed')
        installer_return()
        wait_node(lambda n:enabled_label(n,'Open sample PDF',{MANAGER}),
            'fresh install success callback opened optional PDF guidance')
        tap('Later'); current(MANAGER)
        filter_reader()
        card_action('Set as default'); tap('Open sample PDF')
        wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'competing resolver after optional skip')
        shell('input','keyevent','4'); current(MANAGER)
        print('PASS: real fresh install callback, Later, native resolver remained available',flush=True)

    elif scenario=='reader-once':
        search_reader()
        tap('Later'); current(MANAGER) # skip without launching or setting anything
        sample()
        wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'competing handler')
        shell('input','keyevent','4'); current(MANAGER) # cancel native resolver
        sample(); tap('PDF Reader by Paker'); tap('Just once')
        current(READER); assert_reader_render()
        print('PASS: native resolver cancel and Reader Just once rendered one page', flush=True)
        start_manager(); sample()
        wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'resolver again after Just once')
        shell('input','keyevent','4'); current(MANAGER)
        print('PASS: Just once did not establish a default',flush=True)

    elif scenario=='editor-once':
        # The allowlist includes Editor separately. Verify its own card and
        # actual PDF ACTION_VIEW receiver, not simply a source manifest match.
        search_reader(); tap('Later'); current(MANAGER)
        sample()
        wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'competing handler offered alongside Editor')
        tap(TARGET_NAME); tap('Just once'); current(EDITOR)
        end=time.monotonic()+120
        dismissed=False
        while time.monotonic()<end:
            try:
                nodes=[n for n in dump().iter('node') if n.get('package')==EDITOR]
            except (subprocess.CalledProcessError, ET.ParseError):
                time.sleep(1)
                continue
            # The pinned production Editor may show its own update notice.
            # Exercise the normal Later action only on the exact update dialog.
            for dialog in (n for n in nodes if n.get('class')=='android.app.Dialog'):
                children=list(dialog.iter('node'))
                update_title=any(re.fullmatch(r'New version: \d+(?:\.\d+)+',n.get('text',''))
                    for n in children)
                update_message=any(n.get('text','').startswith('You have version ')
                    and 'ready to download' in n.get('text','') for n in children)
                later=[n for n in children if enabled_label(n,'Later',{EDITOR}) and n.get('clickable')=='true']
                if update_title and update_message and len(later)==1 and not dismissed:
                    click_node(later[0])
                    dismissed=True
                    print('Deferred Editor own newer-release dialog via its Later button',flush=True)
                    break
            else:
                titles=[n.get('text','')+' '+n.get('content-desc','') for n in nodes]
                title=any('Paker-example.pdf' in t for t in titles)
                pages=any('Page 1 of 1' in t for t in titles)
                if title and pages:
                    current(EDITOR)
                    break
            time.sleep(1)
        else:
            raise AssertionError('Expected Editor sample filename and one-page state')
        print('PASS: Editor own Manager card and real native resolver opened the sample PDF (one page)',flush=True)
        start_manager(); sample()
        wait_node(lambda n:node_match(n,'PS012 PDF competitor'),'resolver again after Editor Just once')
        shell('input','keyevent','4'); current(MANAGER)
        print('PASS: Editor Just once did not establish a default',flush=True)

    elif scenario=='competitor-update':
        previous=target_version()
        assert previous==1110,'Pinned previous Reader versionCode 1110 required for an actual update'
        search_reader(); tap('Later'); current(MANAGER)
        sample()
        # Separate clean emulator: no previous last-used Reader selection.
        # Selecting the alternative after Reader Just once on the same
        # emulator can auto-launch it once while Always remains tied to Reader.
        wait_node(lambda n:node_match(n,'PDF Reader by Paker'),'Reader offered')
        tap('PS012 PDF competitor')
        choice=wait_node(always,'explicit enabled native Always for fresh competitor selection')
        print('Native Always button enabled after initial competitor selection',flush=True)
        click_node(choice)
        current(COMPETITOR); wait_node(opened,'actual synthetic PDF and read-only content grant after Always')
        start_manager(); sample()
        current(COMPETITOR); wait_node(opened,'existing competing default preserved')
        print('PASS: explicit native Always and subsequent ordinary VIEW opened competing PDF handler',flush=True)
        start_manager()
        begin_install('Update',False)
        confirm_install(False)
        upgraded=wait_version(lambda v:v is not None and v>previous,'actual Reader upgrade versionCode')
        installer_return(); assert_no_association_prompt()
        print('Actual Reader package upgrade:',previous,'->',upgraded,flush=True)
        filter_reader()
        card_action('Set as default'); tap('Open sample PDF')
        current(COMPETITOR); wait_node(opened,'existing competing default preserved after actual Manager update')
        print('PASS: actual Manager update did not prompt or overwrite existing competing default',flush=True)
except Exception:
    print(shell('dumpsys','activity','activities'))
    print(shell('logcat','-d','-s','AndroidRuntime','ActivityManager'))
    try: print(ET.tostring(dump(),encoding='unicode'))
    except Exception: pass
    raise

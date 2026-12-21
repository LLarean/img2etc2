#!/usr/bin/env python3
"""Builds and verifies the IMG2ETC2 .unitypackage.

The archive installs into Assets/Tools/IMG2ETC2/ (see Documentation~/FIX_PLAN.md §3.2).
Only Editor/ content is packaged: repo-level files (package.json, README,
LICENSE, Documentation~/...) must not end up in a user's project.

Usage:
    python3 build_unitypackage.py [output.unitypackage]
    python3 build_unitypackage.py --verify output.unitypackage
    python3 build_unitypackage.py --selftest
"""

import gzip
import os
import re
import shutil
import sys
import tarfile
import tempfile
import uuid

INSTALL_PREFIX = 'Assets/Tools/IMG2ETC2'
CONTENT_DIR = 'Editor'

REPO_ROOT = os.path.dirname(os.path.abspath(__file__))

# Deterministic GUID for the install root folder: stable across builds and
# machines, so re-importing an updated package keeps the folder GUID.
ROOT_FOLDER_GUID = uuid.uuid5(uuid.NAMESPACE_URL, INSTALL_PREFIX).hex
UNITY_TAR_FILENAME = 'archtemp.tar'


def _parse_guid(lines):
    for line in lines:
        match = re.fullmatch(r'guid:\s*([a-f0-9]{32})\s*', line)
        if match:
            return match.group(1)
    return None


def read_guid(meta_path):
    with open(meta_path, 'r', encoding='utf-8') as f:
        guid = _parse_guid(f)
    if guid is None:
        raise ValueError(f'no valid guid in {meta_path}')
    return guid


def repo_files():
    """Non-.meta files under Editor/ that must ship, as (relative path, full path)."""
    content_root = os.path.join(REPO_ROOT, CONTENT_DIR)
    result = []
    for dirpath, dirnames, filenames in os.walk(content_root):
        dirnames.sort()
        for fname in sorted(filenames):
            if fname.endswith('.meta'):
                continue
            full_path = os.path.join(dirpath, fname)
            rel_path = os.path.relpath(full_path, content_root).replace('\\', '/')
            if not os.path.exists(full_path + '.meta'):
                raise ValueError(f'missing .meta for {full_path}')
            result.append((rel_path, full_path))
    if not result:
        raise ValueError(f'no files found under {content_root}')
    return result


def package_entries():
    """Entries a correct archive must contain.

    Returns tuples (pathname, guid, is_folder, asset_src, meta_src) where
    asset_src/meta_src are None for the root folder entry whose .meta is
    generated rather than read from the repo.
    """
    entries = [(INSTALL_PREFIX, ROOT_FOLDER_GUID, True, None, None)]
    editor_meta = os.path.join(REPO_ROOT, CONTENT_DIR + '.meta')
    entries.append((f'{INSTALL_PREFIX}/{CONTENT_DIR}', read_guid(editor_meta),
                    True, None, editor_meta))
    for rel_path, full_path in repo_files():
        entries.append((f'{INSTALL_PREFIX}/{CONTENT_DIR}/{rel_path}',
                        read_guid(full_path + '.meta'), False, full_path,
                        full_path + '.meta'))
    return entries


def folder_meta(guid):
    return f'fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\n'


def build(output_path):
    entries = package_entries()
    with tempfile.TemporaryDirectory() as tmpdir:
        for pathname, guid, _is_folder, asset_src, meta_src in entries:
            guid_dir = os.path.join(tmpdir, guid)
            os.makedirs(guid_dir)
            if asset_src:
                shutil.copy2(asset_src, os.path.join(guid_dir, 'asset'))
            if meta_src:
                shutil.copy2(meta_src, os.path.join(guid_dir, 'asset.meta'))
            else:
                with open(os.path.join(guid_dir, 'asset.meta'), 'w', encoding='utf-8') as f:
                    f.write(folder_meta(guid))
            with open(os.path.join(guid_dir, 'pathname'), 'w', encoding='utf-8') as f:
                f.write(pathname)
        # Unity's importer expects the gzip member to be named like a native export.
        with open(output_path, 'wb') as output:
            with gzip.GzipFile(filename=UNITY_TAR_FILENAME, mode='wb', fileobj=output) as compressed:
                with tarfile.open(fileobj=compressed, mode='w', format=tarfile.GNU_FORMAT) as tar:
                    for guid in sorted(os.listdir(tmpdir)):
                        tar.add(os.path.join(tmpdir, guid), arcname=guid)
    file_count = sum(1 for e in entries if not e[2])
    print(f'Built: {output_path} ({file_count} files, '
          f'{len(entries) - file_count} folders under {INSTALL_PREFIX}/)')


def _read_entries(archive_path):
    """Read each GUID directory's pathname, asset presence, and metadata GUID."""
    entries = {}
    errors = []
    with tarfile.open(archive_path, 'r:gz') as tar:
        for m in tar.getmembers():
            if m.isdir():
                continue
            name = m.name[2:] if m.name.startswith('./') else m.name
            parts = name.replace('\\', '/').split('/')
            if len(parts) != 2 or not parts[0] or not parts[1]:
                errors.append(f'unexpected tar member: {m.name}')
                continue
            guid, kind = parts
            if kind not in ('asset', 'asset.meta', 'pathname'):
                errors.append(f'unexpected member "{kind}" in {m.name}')
                continue
            if not m.isfile():
                errors.append(f'expected a regular file: {m.name}')
                continue
            entry = entries.setdefault(guid, {})
            if kind in entry:
                errors.append(f'duplicate tar member for GUID {guid}: {kind}')
                continue
            if kind == 'pathname':
                entry[kind] = tar.extractfile(m).read().decode('utf-8').strip()
            elif kind == 'asset':
                entry[kind] = True
            else:
                try:
                    entry[kind] = _parse_guid(tar.extractfile(m).read().decode('utf-8').splitlines())
                except UnicodeDecodeError:
                    entry[kind] = None
    return entries, errors


def verify_package(archive_path, expected):
    """Check the archive against expected entries; return a list of errors."""
    entries, errors = _read_entries(archive_path)
    by_path = {}
    for guid, entry in entries.items():
        pathname = entry.get('pathname')
        if not pathname:
            errors.append(f'entry {guid}: missing pathname')
            continue
        if 'asset.meta' not in entry:
            errors.append(f'{pathname}: missing asset.meta')
        elif entry['asset.meta'] != guid:
            errors.append(f'{pathname}: asset.meta GUID {entry["asset.meta"]!r} != archive GUID {guid}')
        by_path.setdefault(pathname, []).append(guid)

    expected_by_path = {e[0]: e for e in expected}
    for pathname, guid, is_folder, _asset, _meta in expected:
        guids = by_path.get(pathname)
        if not guids:
            errors.append(f'missing required entry: {pathname}')
            continue
        if len(guids) > 1:
            errors.append(f'{pathname}: appears {len(guids)} times in archive')
            continue
        if guids[0] != guid:
            errors.append(f'{pathname}: GUID {guids[0]} != expected {guid}')
        has_asset = 'asset' in entries[guids[0]]
        if is_folder and has_asset:
            errors.append(f'{pathname}: folder entry must not have asset payload')
        if not is_folder and not has_asset:
            errors.append(f'{pathname}: missing asset payload')

    for pathname in by_path:
        if pathname not in expected_by_path:
            where = (f' (outside {INSTALL_PREFIX}/)'
                     if not pathname.startswith(INSTALL_PREFIX + '/') else '')
            errors.append(f'unexpected entry: {pathname}{where}')
    return errors


def _write_test_archive(path, items):
    """Build a fixture from (pathname, guid, is_folder, overrides) tuples."""
    with tempfile.TemporaryDirectory() as tmpdir:
        for pathname, guid, is_folder, overrides in items:
            guid_dir = os.path.join(tmpdir, guid)
            os.makedirs(guid_dir, exist_ok=True)
            if not is_folder or overrides.get('folder_with_asset'):
                with open(os.path.join(guid_dir, 'asset'), 'w') as f:
                    f.write('x')
            with open(os.path.join(guid_dir, 'asset.meta'), 'w') as f:
                f.write(f'guid: {overrides.get("meta_guid", guid)}')
            with open(os.path.join(guid_dir, 'pathname'), 'w') as f:
                f.write(pathname)
        with tarfile.open(path, 'w:gz') as tar:
            for _pathname, guid, _is_folder, overrides in items:
                tar.add(os.path.join(tmpdir, guid), arcname=guid)
                duplicate_member = overrides.get('duplicate_member')
                if duplicate_member:
                    tar.add(os.path.join(tmpdir, guid, duplicate_member),
                            arcname=f'{guid}/{duplicate_member}')


def selftest():
    """Feed the verifier synthetic archives, including defective ones."""
    prefix = INSTALL_PREFIX
    good = [
        (prefix, 'f' * 32, True, {}),
        (f'{prefix}/Editor', 'e' * 32, True, {}),
        (f'{prefix}/Editor/A.cs', 'a' * 32, False, {}),
        (f'{prefix}/Editor/B.cs', 'b' * 32, False, {}),
    ]
    expected = [(p, g, is_folder, None, None) for p, g, is_folder, _ in good]
    cases = [
        ('valid archive', good, []),
        ('missing file', good[:-1], ['missing required entry']),
        ('wrong guid', [good[0], good[1],
                        (f'{prefix}/Editor/A.cs', 'c' * 32, False, {}),
                        good[3]], ['!= expected']),
        ('duplicate guid', good[:-1] + [
            (f'{prefix}/Editor/C.cs', 'a' * 32, False, {})], ['duplicate tar member']),
        ('wrong metadata guid', good[:-1] + [
            (*good[-1][:3], {'meta_guid': 'c' * 32})], ['asset.meta GUID']),
        ('duplicate asset payload', good[:-1] + [
            (*good[-1][:3], {'duplicate_member': 'asset'})], ['duplicate tar member']),
        ('duplicate metadata', good[:-1] + [
            (*good[-1][:3], {'duplicate_member': 'asset.meta'})], ['duplicate tar member']),
        ('outside prefix', good + [
            ('Assets/Elsewhere/X.cs', 'd' * 32, False, {})], ['unexpected entry']),
        ('folder with asset', [good[0],
                               (f'{prefix}/Editor', 'e' * 32, True, {'folder_with_asset': True}),
                               good[2], good[3]],
         ['must not have asset payload']),
    ]
    ok = True
    with tempfile.TemporaryDirectory() as tmpdir:
        built_path = os.path.join(tmpdir, 'built.unitypackage')
        build(built_path)
        expected_name = (UNITY_TAR_FILENAME + '\0').encode('ascii')
        with open(built_path, 'rb') as built:
            header = built.read(10)
            name_matches = bool(header[3] & 0x08) and built.read(len(expected_name)) == expected_name
        errors = verify_package(built_path, package_entries())
        ok = name_matches and not errors
        print('PASS: built archive' if ok else f'FAIL: built archive (gzip name: {name_matches}, {errors})')

        for name, items, want_errors in cases:
            path = os.path.join(tmpdir, name.replace(' ', '_') + '.unitypackage')
            _write_test_archive(path, items)
            errors = verify_package(path, expected)
            failed = False
            if not want_errors and errors:
                failed = True
            for want in want_errors:
                if not any(want in e for e in errors):
                    failed = True
            status = 'FAIL' if failed else 'PASS'
            ok = ok and not failed
            print(f'{status}: {name}' + (f' (expected "{want_errors[0]}", got: {errors})'
                                         if failed and want_errors else ''))
    print('Selftest: ' + ('all cases pass' if ok else 'FAILED'))
    return ok


def main():
    args = sys.argv[1:]
    if args and args[0] == '--selftest':
        sys.exit(0 if selftest() else 1)
    if args and args[0] == '--verify':
        if len(args) != 2:
            print('usage: build_unitypackage.py --verify <archive>', file=sys.stderr)
            sys.exit(2)
        errors = verify_package(args[1], package_entries())
        if errors:
            for e in errors:
                print(f'ERROR: {e}', file=sys.stderr)
            sys.exit(1)
        print(f'OK: {args[1]} matches repo state ({INSTALL_PREFIX}/)')
        return
    out = args[0] if args else 'IMG2ETC2.unitypackage'
    build(out)


if __name__ == '__main__':
    main()

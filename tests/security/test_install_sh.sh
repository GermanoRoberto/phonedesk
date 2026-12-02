#!/usr/bin/env bash
# Automated security tests for install.sh: SHA-256 strict abort (sha256sum & shasum -a 256) and safe_rm_dir guards.
set -u

REPO="$(cd "$(dirname "$0")/../.." && pwd)"
SCRIPT="$REPO/install.sh"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

SAMPLE="$TMP/NuvraDockAgent-1.0.7-linux-x64.tar.gz"
printf 'sample tar payload' > "$SAMPLE"

if command -v sha256sum >/dev/null 2>&1; then
  GOOD_HASH="$(sha256sum "$SAMPLE" | awk '{print tolower($1)}')"
elif command -v shasum >/dev/null 2>&1; then
  GOOD_HASH="$(shasum -a 256 "$SAMPLE" | awk '{print tolower($1)}')"
else
  GOOD_HASH="$(python3 -c "import hashlib,sys; print(hashlib.sha256(open(sys.argv[1],'rb').read()).hexdigest())" "$SAMPLE")"
fi
BAD_HASH="0000000000000000000000000000000000000000000000000000000000000000"

printf '%s  NuvraDockAgent-1.0.7-linux-x64.tar.gz\n' "$GOOD_HASH" > "$TMP/sums_good.txt"
printf '%s  NuvraDockAgent-1.0.7-linux-x64.tar.gz\n' "$BAD_HASH" > "$TMP/sums_bad.txt"
printf '%s  other-file.tar.gz\n' "$GOOD_HASH" > "$TMP/sums_missing_entry.txt"
MISSING_SUMS="$TMP/does_not_exist.txt"

bash -n "$SCRIPT" || exit 1

# Native platform checksum tool test
bash "$SCRIPT" --verify-test "$SAMPLE" "$TMP/sums_good.txt" "NuvraDockAgent-1.0.7-linux-x64.tar.gz" >/dev/null 2>&1; ec_g=$?
bash "$SCRIPT" --verify-test "$SAMPLE" "$TMP/sums_bad.txt" "NuvraDockAgent-1.0.7-linux-x64.tar.gz" >/dev/null 2>&1; ec_b=$?
bash "$SCRIPT" --verify-test "$SAMPLE" "$TMP/sums_missing_entry.txt" "NuvraDockAgent-1.0.7-linux-x64.tar.gz" >/dev/null 2>&1; ec_e=$?
bash "$SCRIPT" --verify-test "$SAMPLE" "$MISSING_SUMS" "NuvraDockAgent-1.0.7-linux-x64.tar.gz" >/dev/null 2>&1; ec_m=$?
echo "native    | valid=$ec_g mismatch=$ec_b missing_entry=$ec_e missing_file=$ec_m"
[ "$ec_g" -eq 0 ] && [ "$ec_b" -ne 0 ] && [ "$ec_e" -ne 0 ] && [ "$ec_m" -ne 0 ] || exit 1

# Safe uninstall path guards
LDIR="$HOME/.local/share/NuvraDock"
CDIR="$HOME/.config/NuvraDock"
bash "$SCRIPT" --test-safe-rm "$LDIR/app" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_ok1=$?
bash "$SCRIPT" --test-safe-rm "$CDIR" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_ok2=$?
bash "$SCRIPT" --test-safe-rm "" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_bad1=$?
bash "$SCRIPT" --test-safe-rm "/" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_bad2=$?
bash "$SCRIPT" --test-safe-rm "$HOME" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_bad3=$?
bash "$SCRIPT" --test-safe-rm "$HOME/.config/OtherApp" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_bad4=$?
bash "$SCRIPT" --test-safe-rm "$LDIR/../OtherApp" "$LDIR" "$CDIR" >/dev/null 2>&1; ec_bad5=$?
echo "safe_rm   | ok_app=$ec_ok1 ok_cfg=$ec_ok2 empty=$ec_bad1 root=$ec_bad2 home=$ec_bad3 other=$ec_bad4 traversal=$ec_bad5"
[ "$ec_ok1" -eq 0 ] && [ "$ec_ok2" -eq 0 ] && [ "$ec_bad1" -ne 0 ] && [ "$ec_bad2" -ne 0 ] && [ "$ec_bad3" -ne 0 ] && [ "$ec_bad4" -ne 0 ] && [ "$ec_bad5" -ne 0 ] || exit 1

echo "ALL_INSTALL_SH_SECURITY_TESTS_PASSED"

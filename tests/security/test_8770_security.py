#!/usr/bin/env python3
"""Automated security integration test for Nuvra Dock port 8770 (loopback auth, 403 admin block, 429 rate limit, CSP)."""
import json
import os
import platform
import shutil
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TFM = "net10.0-windows10.0.19041.0" if platform.system() == "Windows" else "net10.0"
DLL = os.path.join(REPO, "agent", "NuvraDock.Agent", "bin", "Release", TFM, "NuvraDockAgent.dll")
TOKEN = "test_256bit_token_value_1234567890abcdef1234567890"


def req(url, method="GET", headers=None, data=None):
    r = urllib.request.Request(url, method=method, headers=headers or {}, data=data)
    try:
        with urllib.request.urlopen(r, timeout=5) as resp:
            return resp.status, dict(resp.headers)
    except urllib.error.HTTPError as e:
        return e.code, dict(e.headers)


def main():
    if not os.path.exists(DLL):
        print(f"ERROR: built DLL not found at {DLL}", file=sys.stderr)
        return 1

    tmp = tempfile.mkdtemp(prefix="nuvra-sec-test-")
    cfg_path = os.path.join(tmp, "config.json")
    log_path = os.path.join(tmp, "agent.out")
    with open(cfg_path, "w", encoding="utf-8") as f:
        json.dump({
            "lan": {
                "enabled": False,
                "port": 18766,
                "token": TOKEN,
                "webhookToken": "webhook_separate_token_1234567890abcdef",
                "webEnabled": True,
                "webPort": 18770,
                "webRequireToken": True,
                "adbWifiAuto": False,
            },
            "codexBar": {"enabled": False},
        }, f)

    log_f = open(log_path, "w", encoding="utf-8")
    proc = subprocess.Popen(
        ["dotnet", DLL, "--port", "18765", "--config", cfg_path],
        stdout=log_f,
        stderr=subprocess.STDOUT,
    )

    try:
        ready = False
        idx_headers = {}
        for _ in range(60):
            if proc.poll() is not None:
                break
            try:
                st, idx_headers = req("http://127.0.0.1:18770/index.html")
                if st == 200:
                    ready = True
                    break
            except Exception:
                time.sleep(0.25)

        if not ready:
            log_f.close()
            print("AGENT_NOT_READY exit=", proc.poll())
            print(open(log_path, encoding="utf-8", errors="ignore").read()[:2000])
            return 1

        csp = idx_headers.get("Content-Security-Policy", "")
        assert "frame-src 'none'" in csp and "object-src 'none'" in csp, f"Missing/weak CSP: {csp!r}"

        st_no_tok, _ = req("http://127.0.0.1:18770/api/state")
        st_put_no_tok, _ = req("http://127.0.0.1:18770/api/settings", method="PUT", headers={"Content-Type": "application/json"}, data=b"{}")
        st_put_with_tok, _ = req("http://127.0.0.1:18770/api/settings", method="PUT", headers={"Content-Type": "application/json", "Authorization": "Bearer " + TOKEN}, data=b"{}")
        st_ok, _ = req("http://127.0.0.1:18770/api/state", headers={"Authorization": "Bearer " + TOKEN})

        bad_codes = []
        retry_after = None
        for _ in range(11):
            code, hdrs = req("http://127.0.0.1:18770/api/state", headers={"Authorization": "Bearer wrong"})
            bad_codes.append(code)
            if code == 429:
                retry_after = hdrs.get("Retry-After")
                break

        st_valid_during_lockout, _ = req("http://127.0.0.1:18770/api/state", headers={"Authorization": "Bearer " + TOKEN})
        st_bad_during_lockout, _ = req("http://127.0.0.1:18770/api/state", headers={"Authorization": "Bearer wrong"})

        print(f"CSP={csp}")
        print(f"no_token={st_no_tok} put_no_tok={st_put_no_tok} put_with_tok={st_put_with_tok} valid={st_ok}")
        print(f"brute_force={bad_codes} retry_after={retry_after} valid_during_lockout={st_valid_during_lockout} bad_during_lockout={st_bad_during_lockout}")

        assert st_no_tok == 401
        assert st_put_no_tok == 403
        assert st_put_with_tok == 403
        assert st_ok == 200
        assert 429 in bad_codes and retry_after is not None
        assert st_valid_during_lockout == 200
        assert st_bad_during_lockout == 429
        print("ALL_8770_SECURITY_TESTS_PASSED")
        return 0
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=5)
        except Exception:
            proc.kill()
        try:
            log_f.close()
        except Exception:
            pass
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    raise SystemExit(main())

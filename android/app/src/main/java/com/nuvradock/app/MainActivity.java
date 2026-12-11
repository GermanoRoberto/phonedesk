package com.nuvradock.app;

import android.app.Activity;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.net.Uri;
import android.os.Bundle;
import android.view.Gravity;
import android.view.KeyEvent;
import android.view.View;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import android.widget.TextView;

public class MainActivity extends Activity {
    private WebView webView;
    private TextView loadingOverlay;
    private static final String APP_VERSION = "1.2.0";
    private static final String TARGET_USB_URL = "http://127.0.0.1:8770/";
    private static final String PREFS_NAME = "nuvradock_prefs";
    private static final String KEY_LAN_URL = "lan_fallback_url";
    private static final String KEY_AUTH_TOKEN = "usb_auth_token";
    private static final String KEY_TOKEN_HOST = "auth_token_host";
    /** The pairing entry (activity-alias in the manifest): only the adb shell can start it (android.permission.DUMP). */
    private static final String PAIR_ENTRY = "com.nuvradock.app.PairEntry";
    private static final int USB_PORT = 8770;
    private String activeUrl = TARGET_USB_URL;
    private volatile String currentLoadedUrl = TARGET_USB_URL;
    private int usbFailCount = 0;
    private boolean isRetrying = false;
    private boolean hasLoadedPage = false;
    private boolean lastLoadHadError = false;
    /** Origin (scheme://host:port) of the agent that proved it holds the token for the page now loading; else null. */
    private volatile String verifiedOrigin = null;
    private int loadGeneration = 0;

    public class PhoneDeskInterface {
        @android.webkit.JavascriptInterface
        public void setBrightness(final float brightness) {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        WindowManager.LayoutParams lp = getWindow().getAttributes();
                        lp.screenBrightness = Math.max(0.01f, Math.min(1.0f, brightness));
                        getWindow().setAttributes(lp);
                    } catch (Exception e) {}
                }
            });
        }

        @android.webkit.JavascriptInterface
        public void resetBrightness() {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        WindowManager.LayoutParams lp = getWindow().getAttributes();
                        lp.screenBrightness = WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE;
                        getWindow().setAttributes(lp);
                    } catch (Exception e) {}
                }
            });
        }

        @android.webkit.JavascriptInterface
        public void saveLanFallbackUrl(final String url) {
            // only the real panel (served by an agent that proved it holds the token) may change where we reconnect
            if (!isVerifiedPage(currentLoadedUrl)) return;
            if (isTrustedPanelUrl(url) && !url.contains("127.0.0.1") && !url.contains("localhost")) {
                getSharedPreferences(PREFS_NAME, MODE_PRIVATE).edit().putString(KEY_LAN_URL, url).apply();
            }
        }

        @android.webkit.JavascriptInterface
        public String getAuthToken() {
            // Only the agent itself gets the key: the USB tunnel (127.0.0.1), the address the agent opened us at together
            // with the key, or the Wi-Fi fallback the agent handed over. Another app could open us at any private address.
            // ...and only after that agent proved it already knows the key (agentProvesKey): a page served by another
            // app that took 127.0.0.1:8770 while the USB tunnel was down gets nothing.
            if (!isTokenHost(currentLoadedUrl) || !isVerifiedPage(currentLoadedUrl)) return null;
            return getSavedAuthToken();
        }

        /**
         * The panel lost the computer for a while: try the other way in (USB tunnel or the saved Wi-Fi address),
         * but only if the computer answers there. With the computer off, reloading would replace the panel (and its
         * StandBy clock) with an error page, so the current page stays as it is.
         */
        @android.webkit.JavascriptInterface
        public void reconnectIfReachable() {
            final String current = currentLoadedUrl;
            final String next = (current != null && isLoopbackUrl(current)) ? getSavedLanFallbackUrl() : TARGET_USB_URL;
            if (next == null || next.equals(current) || reconnectProbing) return;
            reconnectProbing = true;
            new Thread(new Runnable() {
                @Override
                public void run() {
                    final boolean reachable = agentAnswers(next);
                    runOnUiThread(new Runnable() {
                        @Override
                        public void run() {
                            reconnectProbing = false;
                            if (!reachable || webView == null) return;
                            if (current != null && !current.equals(currentLoadedUrl)) return;
                            activeUrl = next;
                            loadAppUrl(next);
                        }
                    });
                }
            }, "nuvradock-reconnect").start();
        }

        /** What the volume keys do: "pages" (switch screens), "pcvolume" (the computer's volume) or "off" (the phone's own volume). */
        @android.webkit.JavascriptInterface
        public void setVolumeKeysMode(final String mode) {
            if (!isTrustedPanelUrl(currentLoadedUrl)) return;
            volumeKeysMode = ("pages".equals(mode) || "pcvolume".equals(mode)) ? mode : "off";
        }

        /** Kept for panels from 1.0.8; behaves like reconnectIfReachable(). */
        @android.webkit.JavascriptInterface
        public void reconnect() {
            reconnectIfReachable();
        }
    }

    private volatile boolean reconnectProbing = false;
    /** Set by the panel (Studio › volume keys); every new page starts at "off" until it says otherwise. */
    private volatile String volumeKeysMode = "off";

    @Override
    public boolean dispatchKeyEvent(KeyEvent event) {
        final int code = event.getKeyCode();
        final String mode = volumeKeysMode;
        if ((code == KeyEvent.KEYCODE_VOLUME_UP || code == KeyEvent.KEYCODE_VOLUME_DOWN) && !"off".equals(mode) && webView != null) {
            if (event.getAction() == KeyEvent.ACTION_DOWN && (event.getRepeatCount() == 0 || "pcvolume".equals(mode))) {
                final int dir = code == KeyEvent.KEYCODE_VOLUME_UP ? 1 : -1;
                webView.evaluateJavascript("window.nuvraVolumeKey&&window.nuvraVolumeKey(" + dir + ")", null);
            }
            return true; // the phone's own volume does not change (no system volume panel either)
        }
        return super.dispatchKeyEvent(event);
    }

    /** True when the agent answers at baseUrl within 2.5 s (any HTTP status, e.g. 401 without the token, counts). */
    private static boolean agentAnswers(String baseUrl) {
        java.net.HttpURLConnection conn = null;
        try {
            String probe = baseUrl.endsWith("/") ? baseUrl + "api/state" : baseUrl + "/api/state";
            conn = (java.net.HttpURLConnection) new java.net.URL(probe).openConnection();
            conn.setConnectTimeout(2500);
            conn.setReadTimeout(2500);
            conn.setUseCaches(false);
            conn.setInstanceFollowRedirects(false);
            return conn.getResponseCode() > 0;
        } catch (Exception e) {
            return false;
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    private static String hostOf(String url) {
        try {
            String h = url == null ? null : Uri.parse(url).getHost();
            return h == null ? null : h.toLowerCase(java.util.Locale.ROOT);
        } catch (Exception e) {
            return null;
        }
    }

    private static boolean isLoopbackUrl(String url) {
        String h = hostOf(url);
        return "127.0.0.1".equals(h) || "localhost".equals(h);
    }

    private boolean isVerifiedPage(String url) {
        String o = originOf(url);
        return o != null && o.equals(verifiedOrigin);
    }

    private static String originOf(String url) {
        try {
            Uri u = Uri.parse(url);
            String scheme = u.getScheme(), host = u.getHost();
            if (scheme == null || host == null) return null;
            scheme = scheme.toLowerCase(java.util.Locale.ROOT);
            int port = u.getPort();
            if (port < 0) port = "https".equals(scheme) ? 443 : 80;
            return scheme + "://" + host.toLowerCase(java.util.Locale.ROOT) + ":" + port;
        } catch (Exception e) {
            return null;
        }
    }

    private static int portOf(String url) {
        try {
            Uri u = Uri.parse(url);
            int port = u.getPort();
            return port >= 0 ? port : ("https".equalsIgnoreCase(u.getScheme()) ? 443 : 80);
        } catch (Exception e) {
            return -1;
        }
    }

    private boolean isTokenHost(String url) {
        if (!isTrustedPanelUrl(url)) return false;
        // the USB tunnel is 127.0.0.1:8770 only; any other loopback port belongs to some other app on this phone
        if (isLoopbackUrl(url)) return portOf(url) == USB_PORT;
        String h = hostOf(url);
        if (h == null) return false;
        String tokenHost = getSharedPreferences(PREFS_NAME, MODE_PRIVATE).getString(KEY_TOKEN_HOST, null);
        return h.equals(tokenHost) || h.equals(hostOf(getSavedLanFallbackUrl()));
    }

    private static boolean isValidTokenFormat(String t) {
        if (t == null || t.length() < 16 || t.length() > 128) return false;
        for (int i = 0; i < t.length(); i++) {
            char c = t.charAt(i);
            boolean ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
            if (!ok) return false;
        }
        return true;
    }

    /** True for an intent that came through the DUMP-protected pairing entry (the agent's adb shell), not from another app. */
    private static boolean fromPairEntry(Intent intent) {
        return intent != null && intent.getComponent() != null && PAIR_ENTRY.equals(intent.getComponent().getClassName());
    }

    private void captureIntentAuthToken(Intent intent) {
        if (!fromPairEntry(intent) || !intent.hasExtra("auth_token")) return;
        String t = intent.getStringExtra("auth_token");
        if (isValidTokenFormat(t)) {
            // the address that came with the key is the agent's own (Wi-Fi ADB opens us at the computer's LAN address)
            String u = extractTrustedIntentUrl(intent);
            String h = u != null && !isLoopbackUrl(u) ? hostOf(u) : null;
            getSharedPreferences(PREFS_NAME, MODE_PRIVATE).edit().putString(KEY_AUTH_TOKEN, t).putString(KEY_TOKEN_HOST, h).apply();
        }
    }

    private String getSavedAuthToken() {
        String t = getSharedPreferences(PREFS_NAME, MODE_PRIVATE).getString(KEY_AUTH_TOKEN, null);
        return isValidTokenFormat(t) ? t : null;
    }

    private java.util.Map<String, String> getAppHeaders(String token) {
        java.util.Map<String, String> h = new java.util.HashMap<>();
        h.put("X-NuvraDock-App", APP_VERSION);
        h.put("X-PhoneDesk-App", APP_VERSION);
        h.put("X-PhoneBox-App", APP_VERSION);
        if (token != null) h.put("Authorization", "Bearer " + token);
        return h;
    }

    /**
     * Loads a panel address. The token goes along only to the agent's own address (isTokenHost) and only after the
     * agent there proved it already knows the token (agentProvesKey). An agent that answers without the proof (an older
     * agent, or not the agent) gets the page loaded without the token. When nobody answers in time (the tunnel or the
     * Wi-Fi is not up yet), the page is NOT loaded without the token, which would leave a panel with no data that never
     * retries: before the first page it counts as a failed load (retried in 2 s), and with a page already shown that
     * page stays as it is and the panel's own reconnect tries again later.
     */
    private void loadAppUrl(final String url) {
        if (webView == null || url == null || !isTrustedPanelUrl(url)) return;
        final int generation = ++loadGeneration;
        final String previousUrl = currentLoadedUrl;
        final String previousVerified = verifiedOrigin;
        currentLoadedUrl = url;
        verifiedOrigin = null;
        final String token = getSavedAuthToken();
        if (token == null || !isTokenHost(url)) {
            webView.loadUrl(url, getAppHeaders(null));
            return;
        }
        new Thread(new Runnable() {
            @Override
            public void run() {
                final int proof = agentProvesKey(url, token);
                runOnUiThread(new Runnable() {
                    @Override
                    public void run() {
                        if (generation != loadGeneration || webView == null) return; // a newer load took over
                        if (proof == PROOF_UNREACHABLE) {
                            if (!hasLoadedPage) {
                                handleLoadError();
                            } else {
                                currentLoadedUrl = previousUrl;
                                verifiedOrigin = previousVerified;
                            }
                            return;
                        }
                        boolean proved = proof == PROOF_OK;
                        verifiedOrigin = proved ? originOf(url) : null;
                        webView.loadUrl(url, getAppHeaders(proved ? token : null));
                    }
                });
            }
        }, "nuvradock-verify").start();
    }

    private static final int PROOF_OK = 0;
    /** Something answered, but without a valid proof: an older agent (no /api/phonedesk/hello) or not the agent. */
    private static final int PROOF_WRONG = 1;
    /** Nothing answered in time: try again later instead of loading without the token. */
    private static final int PROOF_UNREACHABLE = 2;

    /**
     * Asks the agent at url's origin for HMAC-SHA256(token, "nuvradock-hello|usb|lan|nonce") over a fresh nonce
     * (GET /api/phonedesk/hello, see Program.AgentHelloProof). Only the real agent knows the token, so another app that
     * listens on 127.0.0.1:8770 while the USB tunnel is down cannot answer; the "usb"/"lan" label stops it from relaying
     * the nonce to the agent over Wi-Fi.
     */
    private static int agentProvesKey(String url, String token) {
        java.net.HttpURLConnection conn = null;
        try {
            String origin = originOf(url);
            if (origin == null) return PROOF_WRONG;
            byte[] raw = new byte[24];
            new java.security.SecureRandom().nextBytes(raw);
            StringBuilder nonce = new StringBuilder();
            for (byte b : raw) nonce.append(String.format(java.util.Locale.ROOT, "%02x", b));
            conn = (java.net.HttpURLConnection) new java.net.URL(origin + "/api/phonedesk/hello?n=" + nonce).openConnection();
            conn.setConnectTimeout(2500);
            conn.setReadTimeout(2500);
            conn.setUseCaches(false);
            conn.setInstanceFollowRedirects(false);
            int code;
            try {
                code = conn.getResponseCode();
            } catch (java.io.IOException e) {
                return PROOF_UNREACHABLE; // refused, timed out, no route
            }
            if (code != 200) return PROOF_WRONG;
            java.io.InputStream in = conn.getInputStream();
            java.io.ByteArrayOutputStream body = new java.io.ByteArrayOutputStream();
            byte[] buf = new byte[1024];
            int n;
            while ((n = in.read(buf)) > 0 && body.size() < 4096) body.write(buf, 0, n);
            String proof = new org.json.JSONObject(body.toString("UTF-8")).optString("proof", "");
            javax.crypto.Mac mac = javax.crypto.Mac.getInstance("HmacSHA256");
            mac.init(new javax.crypto.spec.SecretKeySpec(token.getBytes("UTF-8"), "HmacSHA256"));
            String label = isLoopbackUrl(url) ? "usb" : "lan";
            byte[] expected = mac.doFinal(("nuvradock-hello|" + label + "|" + nonce).getBytes("UTF-8"));
            StringBuilder hex = new StringBuilder();
            for (byte b : expected) hex.append(String.format(java.util.Locale.ROOT, "%02x", b));
            return java.security.MessageDigest.isEqual(hex.toString().getBytes("UTF-8"), proof.getBytes("UTF-8")) ? PROOF_OK : PROOF_WRONG;
        } catch (java.io.IOException e) {
            return PROOF_UNREACHABLE; // the answer was cut off
        } catch (Exception e) {
            return PROOF_WRONG;
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    private static boolean isPrivateIpv4(String host) {
        String[] parts = host.split("\\.", -1);
        if (parts.length != 4) return false;
        int[] o = new int[4];
        for (int i = 0; i < 4; i++) {
            if (parts[i].isEmpty() || parts[i].length() > 3) return false;
            int v = 0;
            for (int j = 0; j < parts[i].length(); j++) {
                char c = parts[i].charAt(j);
                if (c < '0' || c > '9') return false;
                v = v * 10 + (c - '0');
            }
            if (v < 0 || v > 255) return false;
            o[i] = v;
        }
        return (o[0] == 127 && o[1] == 0 && o[2] == 0 && o[3] == 1)
            || (o[0] == 10)
            || (o[0] == 172 && o[1] >= 16 && o[1] <= 31)
            || (o[0] == 192 && o[1] == 168)
            || (o[0] == 100 && o[1] >= 64 && o[1] <= 127); // Tailscale CGNAT (100.64.0.0/10)
    }

    private static boolean isTrustedPanelUrl(String url) {
        if (url == null) return false;
        try {
            Uri uri = Uri.parse(url);
            String scheme = uri.getScheme();
            String host = uri.getHost();
            if (scheme == null || host == null) return false;
            if (!"http".equalsIgnoreCase(scheme) && !"https".equalsIgnoreCase(scheme)) return false;
            String lower = host.toLowerCase(java.util.Locale.ROOT);
            if ("localhost".equals(lower) || isPrivateIpv4(lower)) return true;
            // Allow single-label mDNS hostnames (*.local) without dots before .local
            return lower.endsWith(".local") && lower.length() > 6 && lower.indexOf('.') == lower.length() - 6;
        } catch (Exception e) {
            return false;
        }
    }

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);

        setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE);
        requestWindowFeature(Window.FEATURE_NO_TITLE);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);

        FrameLayout root = new FrameLayout(this);
        root.setBackgroundColor(Color.BLACK);

        webView = new WebView(this);
        webView.setBackgroundColor(Color.BLACK);
        webView.setOverScrollMode(View.OVER_SCROLL_NEVER);
        webView.setVerticalScrollBarEnabled(false);
        webView.setHorizontalScrollBarEnabled(false);
        webView.setVisibility(View.INVISIBLE);

        WebSettings ws = webView.getSettings();
        ws.setJavaScriptEnabled(true);
        ws.setDomStorageEnabled(true);
        // Hardened: never allow file:// or content:// access inside WebView
        ws.setAllowFileAccess(false);
        ws.setAllowContentAccess(false);
        ws.setLoadWithOverviewMode(true);
        ws.setUseWideViewPort(true);
        ws.setMediaPlaybackRequiresUserGesture(false);
        ws.setCacheMode(WebSettings.LOAD_DEFAULT);
        String defaultUa = ws.getUserAgentString();
        ws.setUserAgentString((defaultUa != null ? defaultUa : "Android") + " NuvraDock/" + APP_VERSION);

        PhoneDeskInterface bridge = new PhoneDeskInterface();
        webView.setWebChromeClient(new WebChromeClient());
        webView.addJavascriptInterface(bridge, "NuvraDockNative");
        webView.addJavascriptInterface(bridge, "PhoneDeskNative");

        // Native overlay covers WebView completely until first clean HTTP load (hides Android error robot forever)
        loadingOverlay = new TextView(this);
        loadingOverlay.setBackgroundColor(Color.BLACK);
        loadingOverlay.setTextColor(Color.parseColor("#8E8E93"));
        loadingOverlay.setTextSize(16f);
        loadingOverlay.setGravity(Gravity.CENTER);
        loadingOverlay.setText("Nuvra Dock · Conectando…");

        webView.setWebViewClient(new WebViewClient() {
            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                String url = request != null && request.getUrl() != null ? request.getUrl().toString() : null;
                if (isTrustedPanelUrl(url)) {
                    loadAppUrl(url);
                }
                return true;
            }

            @Override
            public boolean shouldOverrideUrlLoading(WebView view, String url) {
                if (isTrustedPanelUrl(url)) {
                    loadAppUrl(url);
                }
                return true;
            }

            @Override
            public void onPageStarted(WebView view, String url, android.graphics.Bitmap favicon) {
                super.onPageStarted(view, url, favicon);
                currentLoadedUrl = url;
                volumeKeysMode = "off";
                if (isTrustedPanelUrl(url)) {
                    lastLoadHadError = false;
                }
                // a new page starts at the normal brightness: a StandBy dim from the page before must not stick
                resetWindowBrightness();
            }

            @Override
            public void onPageFinished(WebView view, String url) {
                super.onPageFinished(view, url);
                currentLoadedUrl = url;
                if (!lastLoadHadError && isTrustedPanelUrl(url)) {
                    hasLoadedPage = true;
                    webView.setVisibility(View.VISIBLE);
                    loadingOverlay.setVisibility(View.GONE);
                }
            }

            /**
             * Android 8+: the page's renderer died (out of memory on a panel that runs for days, or a WebView update).
             * Without this the whole app closes and stays closed until the computer reconnects. Throw the dead WebView
             * away and build the screen again, which loads the panel anew.
             */
            @Override
            public boolean onRenderProcessGone(WebView view, android.webkit.RenderProcessGoneDetail detail) {
                try {
                    android.view.ViewParent parent = view.getParent();
                    if (parent instanceof android.view.ViewGroup) ((android.view.ViewGroup) parent).removeView(view);
                    view.destroy();
                } catch (Exception e) {}
                if (view == webView) webView = null;
                hasLoadedPage = false;
                isRetrying = false;
                recreate();
                return true;
            }

            @Override
            public void onReceivedError(WebView view, int errorCode, String description, String failingUrl) {
                lastLoadHadError = true;
                handleLoadError();
            }

            @Override
            public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
                if (request != null && request.isForMainFrame()) {
                    lastLoadHadError = true;
                    handleLoadError();
                }
            }
        });

        root.addView(webView, new FrameLayout.LayoutParams(
            FrameLayout.LayoutParams.MATCH_PARENT,
            FrameLayout.LayoutParams.MATCH_PARENT
        ));
        root.addView(loadingOverlay, new FrameLayout.LayoutParams(
            FrameLayout.LayoutParams.MATCH_PARENT,
            FrameLayout.LayoutParams.MATCH_PARENT
        ));

        setContentView(root);
        hideSystemUI();

        captureIntentAuthToken(getIntent());
        String intentUrl = extractTrustedIntentUrl(getIntent());
        if (intentUrl != null) activeUrl = intentUrl;
        loadAppUrl(activeUrl);
    }

    private static String extractTrustedIntentUrl(Intent intent) {
        // the launcher activity is exported: an address from any other app is ignored, only the pairing entry counts
        if (!fromPairEntry(intent)) return null;
        String candidate = null;
        if (intent.hasExtra("url")) candidate = intent.getStringExtra("url");
        else if (intent.getData() != null) candidate = intent.getData().toString();
        return isTrustedPanelUrl(candidate) ? candidate : null;
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        boolean hadToken = fromPairEntry(intent) && intent.hasExtra("auth_token");
        captureIntentAuthToken(intent);
        String u = extractTrustedIntentUrl(intent);
        if ((u != null || hadToken) && webView != null) {
            if (u != null) activeUrl = u;
            hasLoadedPage = false;
            loadingOverlay.setVisibility(View.VISIBLE);
            loadAppUrl(activeUrl);
        } else if (!hasLoadedPage && !isRetrying && webView != null) {
            loadAppUrl(activeUrl);
        }
    }

    private void resetWindowBrightness() {
        try {
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            if (lp.screenBrightness != WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE) {
                lp.screenBrightness = WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE;
                getWindow().setAttributes(lp);
            }
        } catch (Exception e) {}
    }

    private String getSavedLanFallbackUrl() {
        String u = getSharedPreferences(PREFS_NAME, MODE_PRIVATE).getString(KEY_LAN_URL, null);
        return isTrustedPanelUrl(u) ? u : null;
    }

    private void handleLoadError() {
        if (hasLoadedPage || webView == null) return;
        webView.setVisibility(View.INVISIBLE);
        loadingOverlay.setVisibility(View.VISIBLE);
        if (isRetrying) return;
        isRetrying = true;
        usbFailCount++;
        final String lanFallback = getSavedLanFallbackUrl();
        if (lanFallback != null && usbFailCount >= 2) {
            activeUrl = TARGET_USB_URL.equals(activeUrl) ? lanFallback : TARGET_USB_URL;
        }
        webView.postDelayed(new Runnable() {
            @Override
            public void run() {
                isRetrying = false;
                if (!hasLoadedPage && webView != null) {
                    loadAppUrl(activeUrl);
                }
            }
        }, 2000);
    }

    @Override
    protected void onResume() {
        super.onResume();
        hideSystemUI();
        if (!hasLoadedPage && !isRetrying && webView != null) {
            loadAppUrl(activeUrl);
        }
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) hideSystemUI();
    }

    private void hideSystemUI() {
        View decor = getWindow().getDecorView();
        decor.setSystemUiVisibility(
            View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
            | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
            | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
            | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
            | View.SYSTEM_UI_FLAG_FULLSCREEN
        );
    }

    @Override
    public void onBackPressed() {
        if (webView != null && webView.canGoBack()) {
            webView.goBack();
        }
    }
}

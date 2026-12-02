package com.nuvradock.app;

import android.app.Activity;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.net.Uri;
import android.os.Bundle;
import android.view.Gravity;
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
    private static final String APP_VERSION = "1.0.6";
    private static final String TARGET_USB_URL = "http://127.0.0.1:8770/";
    private static final String PREFS_NAME = "nuvradock_prefs";
    private static final String KEY_LAN_URL = "lan_fallback_url";
    private static final String KEY_AUTH_TOKEN = "usb_auth_token";
    private String activeUrl = TARGET_USB_URL;
    private volatile String currentLoadedUrl = TARGET_USB_URL;
    private int usbFailCount = 0;
    private boolean isRetrying = false;
    private boolean hasLoadedPage = false;
    private boolean lastLoadHadError = false;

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
            if (isTrustedPanelUrl(url) && !url.contains("127.0.0.1") && !url.contains("localhost")) {
                getSharedPreferences(PREFS_NAME, MODE_PRIVATE).edit().putString(KEY_LAN_URL, url).apply();
            }
        }

        @android.webkit.JavascriptInterface
        public String getAuthToken() {
            if (!isTrustedPanelUrl(currentLoadedUrl)) return null;
            return getSavedAuthToken();
        }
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

    private void captureIntentAuthToken(Intent intent) {
        if (intent == null || !intent.hasExtra("auth_token")) return;
        String t = intent.getStringExtra("auth_token");
        if (isValidTokenFormat(t)) {
            getSharedPreferences(PREFS_NAME, MODE_PRIVATE).edit().putString(KEY_AUTH_TOKEN, t).apply();
        }
    }

    private String getSavedAuthToken() {
        String t = getSharedPreferences(PREFS_NAME, MODE_PRIVATE).getString(KEY_AUTH_TOKEN, null);
        return isValidTokenFormat(t) ? t : null;
    }

    private java.util.Map<String, String> getAppHeaders() {
        java.util.Map<String, String> h = new java.util.HashMap<>();
        h.put("X-NuvraDock-App", APP_VERSION);
        h.put("X-PhoneDesk-App", APP_VERSION);
        h.put("X-PhoneBox-App", APP_VERSION);
        String tok = getSavedAuthToken();
        if (tok != null) h.put("Authorization", "Bearer " + tok);
        return h;
    }

    private void loadAppUrl(String url) {
        if (webView != null && url != null && isTrustedPanelUrl(url)) {
            currentLoadedUrl = url;
            webView.loadUrl(url, getAppHeaders());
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
        ws.setDatabaseEnabled(true);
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
                if (isTrustedPanelUrl(url)) {
                    lastLoadHadError = false;
                }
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
        if (intent == null) return null;
        String candidate = null;
        if (intent.hasExtra("url")) candidate = intent.getStringExtra("url");
        else if (intent.getData() != null) candidate = intent.getData().toString();
        return isTrustedPanelUrl(candidate) ? candidate : null;
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        boolean hadToken = intent != null && intent.hasExtra("auth_token");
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

    private String getSavedLanFallbackUrl() {
        String u = getSharedPreferences(PREFS_NAME, MODE_PRIVATE).getString(KEY_LAN_URL, null);
        return isTrustedPanelUrl(u) ? u : null;
    }

    private void handleLoadError() {
        if (hasLoadedPage) return;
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

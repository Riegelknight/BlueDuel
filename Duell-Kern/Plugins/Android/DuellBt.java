package com.duell;

import android.annotation.SuppressLint;
import android.bluetooth.*;
import android.bluetooth.le.*;
import android.content.Context;
import android.os.ParcelUuid;
import android.os.SystemClock;

import java.io.Closeable;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.util.ArrayDeque;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import java.util.concurrent.ConcurrentLinkedQueue;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * Bluetooth-only link between two headsets. No Wi-Fi, no internet, no Meta services.
 * Main path:  both advertise over BLE and search at the same time; whoever finds the other first opens an L2CAP channel (no pairing) and is the guest,
 * the one who was found is the host. After a lost connection both keep their part.
 * Spare path: classic RFCOMM, only between headsets that were already paired in the system settings.
 */
@SuppressLint("MissingPermission")
public final class DuellBt {
    static final UUID SERVICE = UUID.fromString("6f0d1c52-3b1e-4c8e-9d5a-52494654304c");
    static final byte VERSION = 2;
    public static final int IDLE = 0, SEARCHING = 1, CONNECTED = 2, FAILED = 3;

    private static final Object lock = new Object();
    private static final ConcurrentLinkedQueue<String> logs = new ConcurrentLinkedQueue<>();
    private static final ConcurrentLinkedQueue<byte[]> inbox = new ConcurrentLinkedQueue<>();
    private static final ArrayDeque<byte[]> reliable = new ArrayDeque<>();
    private static byte[] latest;                       // newest pose only: an old one is never worth sending
    private static final Set<Closeable> open = new HashSet<>();
    private static volatile int state = IDLE;
    private static volatile int gen;                    // every start/stop makes older threads quit
    private static BluetoothSocket sock;
    private static BluetoothGatt gatt;
    private static BluetoothLeAdvertiser adv;
    private static AdvertiseCallback advCb;
    private static BluetoothLeScanner scanner;
    private static ScanCallback scanCb;
    private static String via = "";
    private static volatile boolean hosting;            // this headset was found by the other one
    private static int me;                              // a drawn number: the smaller one connects at once, the larger one waits a moment
    private static final int GUEST = 0, HOST = 0xFFFFFF, PATIENCE = 3500;

    private DuellBt() { }

    static void log(String s) { logs.add(s); android.util.Log.i("DuellBt", s); }
    public static String pollLog() { String s = logs.poll(); return s == null ? "" : s; }
    public static int state() { return state; }
    public static String via() { return via; }
    public static boolean hosting() { return hosting; }
    public static byte[] poll() { byte[] b = inbox.poll(); return b == null ? new byte[0] : b; }

    public static void send(byte[] data, boolean onlyLatest) {
        synchronized (reliable) {
            if (state != CONNECTED) return;
            if (onlyLatest) latest = data; else reliable.add(data);
            reliable.notifyAll();
        }
    }

    /** part: 0 = whoever finds the other first, 1 = only be found (host), 2 = only search (guest). */
    public static void start(final Context ctx, final int part) {
        stop();
        final int g;
        synchronized (lock) { g = ++gen; state = SEARCHING; me = part == 1 ? HOST : part == 2 ? GUEST : 1 + new java.util.Random().nextInt(HOST - 1); }
        try {
            BluetoothManager m = (BluetoothManager) ctx.getSystemService(Context.BLUETOOTH_SERVICE);
            BluetoothAdapter a = m == null ? null : m.getAdapter();
            if (a == null) { fail(g, "Kein Bluetooth-Adapter fuer Apps sichtbar"); return; }
            if (!a.isEnabled()) { fail(g, "Bluetooth ist ausgeschaltet"); return; }
            log("BLE: Werbung=" + (a.getBluetoothLeAdvertiser() != null) + " Mehrfach=" + a.isMultipleAdvertisementSupported()
                    + " Scanner=" + (a.getBluetoothLeScanner() != null) + " 2M=" + a.isLe2MPhySupported());
            if (part != 2) { hostClassic(a, g); hostBle(a, g); }
            if (part != 1) { scan(ctx, a, g); joinPaired(a, g); }
        } catch (Throwable t) { fail(g, "Start: " + t); }
    }

    /** Until Android 11 a Bluetooth search only reports devices while the location switch is on. */
    public static boolean locationOff(Context ctx) {
        if (android.os.Build.VERSION.SDK_INT >= 31) return false;
        android.location.LocationManager m = (android.location.LocationManager) ctx.getSystemService(Context.LOCATION_SERVICE);
        return m != null && !m.isLocationEnabled();
    }

    public static void stop() {
        synchronized (lock) {
            gen++;
            state = IDLE;
            via = "";
            stopRadio();
            closeAll();
            if (sock != null) { quiet(sock); sock = null; }
            if (gatt != null) { try { gatt.disconnect(); gatt.close(); } catch (Throwable ignored) { } gatt = null; }
        }
        synchronized (reliable) { reliable.clear(); latest = null; reliable.notifyAll(); }
        inbox.clear();
    }

    // ------------------------------------------------------------------ host
    private static void hostBle(BluetoothAdapter a, final int g) {
        try {
            final BluetoothServerSocket srv = a.listenUsingInsecureL2capChannel();
            if (!track(srv, g)) return;
            int psm = srv.getPsm();
            accept(srv, "BLE L2CAP", g);
            final BluetoothLeAdvertiser ad = a.getBluetoothLeAdvertiser();
            if (ad == null) { log("FEHLER: Geraet kann keine BLE-Werbung senden"); return; }
            AdvertiseSettings set = new AdvertiseSettings.Builder()
                    .setAdvertiseMode(AdvertiseSettings.ADVERTISE_MODE_LOW_LATENCY)
                    .setTxPowerLevel(AdvertiseSettings.ADVERTISE_TX_POWER_HIGH)
                    .setConnectable(true).setTimeout(0).build();
            AdvertiseData data = new AdvertiseData.Builder().setIncludeDeviceName(false)
                    .addServiceData(new ParcelUuid(SERVICE), new byte[] { VERSION, (byte) (psm >> 8), (byte) psm, (byte) (me >> 16), (byte) (me >> 8), (byte) me }).build();
            AdvertiseCallback cb = new AdvertiseCallback() {
                @Override public void onStartSuccess(AdvertiseSettings s) { log("Raum ist per BLE sichtbar"); }
                @Override public void onStartFailure(int code) { log("FEHLER: BLE-Werbung abgelehnt, Code " + code); }
            };
            synchronized (lock) {
                if (g != gen) return;
                adv = ad; advCb = cb;
                ad.startAdvertising(set, data, cb);
            }
            log("L2CAP-Kanal offen, PSM " + psm);
        } catch (Throwable t) { log("FEHLER BLE-Host: " + t); }
    }

    private static void hostClassic(BluetoothAdapter a, int g) {
        try {
            BluetoothServerSocket srv = a.listenUsingInsecureRfcommWithServiceRecord("Duell", SERVICE);
            if (track(srv, g)) accept(srv, "Bluetooth RFCOMM", g);
        } catch (Throwable t) { log("RFCOMM-Host nicht moeglich: " + t); }
    }

    private static void accept(final BluetoothServerSocket srv, final String kind, final int g) {
        thread("DuellAccept", new Runnable() { @Override public void run() {
            try { adopt(srv.accept(), kind, g, true); }
            catch (Throwable t) { if (g == gen && state == SEARCHING) log(kind + " accept: " + t); }
        } });
    }

    // ------------------------------------------------------------------ guest
    private static void scan(final Context ctx, BluetoothAdapter a, final int g) {
        final BluetoothLeScanner sc = a.getBluetoothLeScanner();
        if (sc == null) { log("FEHLER: kein BLE-Scanner"); return; }
        final AtomicBoolean busy = new AtomicBoolean();
        final Set<String> seen = new HashSet<>(), old = new HashSet<>();
        final long[] first = { 0 };
        ScanCallback cb = new ScanCallback() {
            @Override public void onScanFailed(int code) { log("FEHLER: BLE-Suche abgelehnt, Code " + code); }
            @Override public void onBatchScanResults(List<ScanResult> l) { for (ScanResult r : l) onScanResult(0, r); }
            @Override public void onScanResult(int type, final ScanResult r) {
                if (g != gen || state != SEARCHING) return;
                if (seen.add(r.getDevice().getAddress()) && seen.size() == 1) log("BLE-Suche empfaengt Signale");
                ScanRecord rec = r.getScanRecord();
                byte[] d = rec == null ? null : rec.getServiceData(new ParcelUuid(SERVICE));
                if (d == null || d.length < 1) return;
                if (d[0] != VERSION || d.length < 6) { if (old.add(r.getDevice().getAddress())) log("Mitspieler hat eine andere Spielversion"); return; }
                int other = ((d[3] & 255) << 16) | ((d[4] & 255) << 8) | (d[5] & 255);
                if (first[0] == 0) { first[0] = SystemClock.elapsedRealtime(); log("Mitspieler gefunden, Signal " + r.getRssi() + " dBm"); }
                // both see each other: only one of them may call, the other one only if nothing happens
                if (other <= me && SystemClock.elapsedRealtime() - first[0] < PATIENCE) return;
                if (!busy.compareAndSet(false, true)) return;
                final int psm = ((d[1] & 255) << 8) | (d[2] & 255);
                thread("DuellConnect", new Runnable() { @Override public void run() {
                    BluetoothSocket s = null;
                    try {
                        s = r.getDevice().createInsecureL2capChannel(psm);
                        if (!track(s, g)) return;
                        s.connect();
                        if (adopt(s, "BLE L2CAP", g, false)) fastInterval(ctx, r.getDevice(), g);
                    } catch (Throwable t) {
                        quiet(s);
                        if (g == gen) log("L2CAP-Verbindung: " + t);
                        SystemClock.sleep(1000);
                        busy.set(false);            // the scan is still running: next advert, next try
                    }
                } });
            }
        };
        synchronized (lock) {
            if (g != gen) return;
            scanner = sc; scanCb = cb;
            sc.startScan(null, new ScanSettings.Builder().setScanMode(ScanSettings.SCAN_MODE_LOW_LATENCY).build(), cb);
        }
        log("Suche Mitspieler per BLE ...");
    }

    /** A GATT client on the same radio link may ask for the short connection interval (about 11-15 ms). */
    private static void fastInterval(Context ctx, BluetoothDevice dev, int g) {
        try {
            BluetoothGatt gt = dev.connectGatt(ctx, false, new BluetoothGattCallback() {
                @Override public void onConnectionStateChange(BluetoothGatt x, int status, int st) {
                    if (st == BluetoothProfile.STATE_CONNECTED)
                        log("Kurzes Funkintervall angefragt: " + x.requestConnectionPriority(BluetoothGatt.CONNECTION_PRIORITY_HIGH));
                }
            }, BluetoothDevice.TRANSPORT_LE);
            synchronized (lock) {
                if (g == gen) gatt = gt; else if (gt != null) gt.close();
            }
        } catch (Throwable t) { log("Funkintervall: " + t); }
    }

    private static void joinPaired(final BluetoothAdapter a, final int g) {
        thread("DuellPaired", new Runnable() { @Override public void run() {
            SystemClock.sleep(12000 + me % 5000);
            while (g == gen && state == SEARCHING) {
                Set<BluetoothDevice> paired = a.getBondedDevices();
                for (BluetoothDevice d : paired) {
                    if (g != gen || state != SEARCHING) return;
                    BluetoothSocket s = null;
                    try {
                        s = d.createInsecureRfcommSocketToServiceRecord(SERVICE);
                        if (!track(s, g)) return;
                        s.connect();
                        if (adopt(s, "Bluetooth RFCOMM", g, false)) return;
                    } catch (Throwable t) { quiet(s); }
                }
                SystemClock.sleep(8000);
            }
        } });
    }

    // ------------------------------------------------------------------ the open channel
    private static boolean adopt(final BluetoothSocket s, String kind, final int g, boolean host) {
        synchronized (lock) {
            if (g != gen || state != SEARCHING) { quiet(s); return false; }
            sock = s;
            hosting = host;
            open.remove(s);
            via = kind;
            stopRadio();
            closeAll();
            synchronized (reliable) { reliable.clear(); latest = null; }
            state = CONNECTED;
        }
        log("VERBUNDEN ueber " + kind + (host ? ", ich bin Host" : ", ich bin Gast"));
        thread("DuellRead", new Runnable() { @Override public void run() {
            try {
                DataInputStream in = new DataInputStream(s.getInputStream());
                while (g == gen) {
                    byte[] b = new byte[in.readUnsignedShort()];
                    in.readFully(b);
                    if (g == gen) inbox.add(b);
                }
            } catch (Throwable t) { lost(g, t); }
        } });
        thread("DuellWrite", new Runnable() { @Override public void run() {
            try {
                DataOutputStream out = new DataOutputStream(s.getOutputStream());
                while (g == gen) {
                    byte[] b;
                    synchronized (reliable) {
                        while (g == gen && reliable.isEmpty() && latest == null) reliable.wait(1000);
                        if (g != gen) return;
                        b = reliable.poll();
                        if (b == null) { b = latest; latest = null; }
                    }
                    byte[] f = new byte[b.length + 2];
                    f[0] = (byte) (b.length >> 8); f[1] = (byte) b.length;
                    System.arraycopy(b, 0, f, 2, b.length);
                    out.write(f);
                    out.flush();
                }
            } catch (Throwable t) { lost(g, t); }
        } });
        return true;
    }

    private static void lost(int g, Throwable t) {
        synchronized (lock) {
            if (g != gen || state != CONNECTED) return;
            state = FAILED;
            quiet(sock);
        }
        log("Verbindung verloren: " + t.getMessage());
    }

    private static void fail(int g, String why) {
        synchronized (lock) { if (g == gen) state = FAILED; }
        log("FEHLER: " + why);
    }

    // ------------------------------------------------------------------ helpers
    private static boolean track(Closeable c, int g) {
        synchronized (lock) {
            if (g != gen || state != SEARCHING) { quiet(c); return false; }
            open.add(c);
            return true;
        }
    }
    private static void closeAll() { for (Closeable c : open) quiet(c); open.clear(); }
    private static void stopRadio() {
        try { if (adv != null) adv.stopAdvertising(advCb); } catch (Throwable ignored) { }
        try { if (scanner != null) scanner.stopScan(scanCb); } catch (Throwable ignored) { }
        adv = null; scanner = null;
    }
    private static void quiet(Closeable c) { try { if (c != null) c.close(); } catch (Throwable ignored) { } }
    private static void thread(String name, Runnable r) { Thread t = new Thread(r, name); t.setDaemon(true); t.start(); }
}

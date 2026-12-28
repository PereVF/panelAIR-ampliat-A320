<?php
/**
 * Plugin Name: panelAIR Licences
 * Description: Llicències de l'app panelAIR (G1000 i A320; abans eren 4: GA-1000, MAIN-32, OVH-32 i PED-32). En pagar una comanda genera un codi per llicència, l'envia al correu de la comanda i el mostra al compte del client. L'app l'activa amb el correu i el codi; cada codi val per a un sol PC (activar-lo en un PC nou bloqueja l'anterior). Interruptor de seguretat: si en 28 dies ningú no prem "I'm here", totes les llicències passen a ser de per vida.
 * Version: 1.1.0
 * Requires PHP: 7.4
 * Requires Plugins: woocommerce
 * Author: Sim Flight Services
 */

// (Pere 2026-12-28) Interruptor de seguretat: perquè cap client perdi mai la llicència si a SFS (Pere és l'únic que hi
// treballa) li passa alguna cosa. Cada dilluns s'envia un correu a l'adreça d'avisos perquè algú entri a la web i premi
// "I'm here" (cal haver entrat al WordPress: un enllaç del correu sol no confirma res, perquè alguns programes de correu
// obren els enllaços sols). Si passen 8 dies sense confirmar, el correu surt cada dia. Si en passen 28, totes les
// llicències passen a ser de per vida: cada client rep per correu un codi de per vida (signat, vàlid en qualsevol PC, sense
// internet, per sempre) i l'app el recull sola el pròxim cop que es connecta. No es pot desfer per als codis ja enviats.

if (!defined('ABSPATH')) exit;

final class PanelAirLicences
{
    const VERSION   = '1.1.0';
    const LICENCES  = ['G1000', 'A320'];   // (Pere 2026-12-24: només 2 llicències)
    // prefix de cada codi (així el client i tu veieu de quina llicència és)
    const PREFIX    = ['G1000' => 'G100', 'A320' => 'A320'];
    const ALPHABET  = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';   // sense 0/O, 1/I
    const OPT_MAP   = 'panelair_products';                    // [llicència => [id de producte, ...]]
    const RATE_MAX  = 30;                                     // consultes de l'app per IP cada 10 minuts
    // interruptor de seguretat
    const SWITCH_DAYS = 28;                                   // dies sense "I'm here": les llicències passen a ser de per vida
    const DAILY_DAYS  = 8;                                    // dies sense "I'm here": l'avís surt cada dia
    const LIFE_PREFIX = 'PANELAIR-LIFE-';
    const LIFE_BATCH  = 30;                                   // correus de per vida per cada passada (cada hora)
    const B32         = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';

    static function table() { global $wpdb; return $wpdb->prefix . 'panelair_licences'; }

    static function init()
    {
        register_activation_hook(__FILE__, [__CLASS__, 'install']);
        register_deactivation_hook(__FILE__, function () { wp_clear_scheduled_hook('panelair_tick'); });
        // interruptor de seguretat: una passada cada hora (avisos, canvi a per vida, correus de per vida)
        add_action('panelair_tick', [__CLASS__, 'tick']);
        add_action('init', function () { if (!wp_next_scheduled('panelair_tick')) wp_schedule_event(time() + 60, 'hourly', 'panelair_tick'); });
        // compatible amb les taules de comandes noves de WooCommerce (HPOS)
        add_action('before_woocommerce_init', function () {
            if (class_exists('\\Automattic\\WooCommerce\\Utilities\\FeaturesUtil'))
                \Automattic\WooCommerce\Utilities\FeaturesUtil::declare_compatibility('custom_order_tables', __FILE__, true);
        });
        add_action('plugins_loaded', [__CLASS__, 'maybe_upgrade']);

        // pagament: generar els codis (es pot cridar diversos cops: no en duplica cap)
        foreach (['woocommerce_payment_complete', 'woocommerce_order_status_processing', 'woocommerce_order_status_completed'] as $h)
            add_action($h, [__CLASS__, 'issue_for_order'], 5);
        // devolució o cancel·lació: els codis de la comanda deixen de valer
        foreach (['woocommerce_order_status_refunded', 'woocommerce_order_status_cancelled'] as $h)
            add_action($h, [__CLASS__, 'revoke_for_order']);

        // els codis al correu de la comanda, a la pàgina de gràcies i al compte del client
        add_action('woocommerce_email_after_order_table', [__CLASS__, 'email_codes'], 10, 4);
        add_action('woocommerce_order_details_after_order_table', [__CLASS__, 'page_codes']);

        add_action('rest_api_init', [__CLASS__, 'rest']);
        add_action('admin_menu', [__CLASS__, 'admin_menu']);
        add_action('admin_post_panelair_save', [__CLASS__, 'admin_save']);
        add_action('admin_post_panelair_action', [__CLASS__, 'admin_action']);
    }

    // ── Instal·lació ──────────────────────────────────────────────────────────────────────────────────────────────
    static function install()
    {
        global $wpdb;
        require_once ABSPATH . 'wp-admin/includes/upgrade.php';
        $t = self::table();
        $c = $wpdb->get_charset_collate();
        dbDelta("CREATE TABLE $t (
            id bigint(20) unsigned NOT NULL AUTO_INCREMENT,
            code varchar(24) NOT NULL,
            licence varchar(10) NOT NULL,
            email varchar(190) NOT NULL,
            order_id bigint(20) unsigned NOT NULL DEFAULT 0,
            item_id bigint(20) unsigned NOT NULL DEFAULT 0,
            seq int(11) NOT NULL DEFAULT 0,
            machine varchar(64) NOT NULL DEFAULT '',
            activated datetime NULL,
            last_seen datetime NULL,
            moves int(11) NOT NULL DEFAULT 0,
            revoked tinyint(1) NOT NULL DEFAULT 0,
            created datetime NOT NULL,
            note varchar(190) NOT NULL DEFAULT '',
            life_sent datetime NULL,
            life_tries int(11) NOT NULL DEFAULT 0,
            PRIMARY KEY  (id),
            UNIQUE KEY code (code),
            UNIQUE KEY item_seq (order_id, item_id, licence, seq),
            KEY email (email)
        ) $c;");
        update_option('panelair_db', self::VERSION);
        // (el compte de dies comença en instal·lar-lo; no es torna a posar a zero en actualitzar-lo)
        if (get_option('panelair_alive') === false) add_option('panelair_alive', time(), '', false);
        if (get_option('panelair_alert_to') === false) add_option('panelair_alert_to', get_option('admin_email'), '', false);
        if (!wp_next_scheduled('panelair_tick')) wp_schedule_event(time() + 60, 'hourly', 'panelair_tick');
    }

    static function maybe_upgrade() { if (get_option('panelair_db') !== self::VERSION) self::install(); }

    static function key()
    {
        static $k = null;
        if ($k === null) $k = openssl_pkey_get_private(require __DIR__ . '/panelair-key.php');
        return $k;
    }

    static function new_code($licence)
    {
        $a = self::ALPHABET; $s = '';
        for ($i = 0; $i < 12; $i++) $s .= $a[random_int(0, strlen($a) - 1)];
        return self::PREFIX[$licence] . '-' . substr($s, 0, 4) . '-' . substr($s, 4, 4) . '-' . substr($s, 8, 4);
    }

    static function norm_code($c) { return strtoupper(trim(preg_replace('/\s+/', '', (string)$c))); }
    static function norm_mail($m) { return strtolower(trim((string)$m)); }

    /** Llicències que dona un producte (segons la pàgina de configuració). */
    static function licences_of_product($pid)
    {
        $map = get_option(self::OPT_MAP, []);
        $out = [];
        foreach (self::LICENCES as $l)
            if (!empty($map[$l]) && in_array((int)$pid, array_map('intval', $map[$l]), true)) $out[] = $l;
        return $out;
    }

    // ── Comandes ──────────────────────────────────────────────────────────────────────────────────────────────────
    static function issue_for_order($order_id)
    {
        global $wpdb;
        $order = wc_get_order($order_id);
        if (!$order) return;
        if (!in_array($order->get_status(), ['processing', 'completed'], true) && !$order->is_paid()) return;
        $email = self::norm_mail($order->get_billing_email());
        if ($email === '') return;
        foreach ($order->get_items() as $item_id => $item) {
            $pid  = $item->get_product_id();
            $vid  = $item->get_variation_id();
            $lics = array_unique(array_merge(self::licences_of_product($pid), $vid ? self::licences_of_product($vid) : []));
            $qty  = max(1, (int)$item->get_quantity());
            foreach ($lics as $l)
                for ($n = 0; $n < $qty; $n++) {
                    for ($try = 0; $try < 5; $try++) {   // (un codi repetit és pràcticament impossible; si passa, se'n fa un altre)
                        $ok = $wpdb->query($wpdb->prepare(
                            "INSERT IGNORE INTO " . self::table() . " (code, licence, email, order_id, item_id, seq, created) VALUES (%s,%s,%s,%d,%d,%d,%s)",
                            self::new_code($l), $l, $email, $order->get_id(), $item_id, $n, current_time('mysql', true)));
                        if ($ok) break;
                        $exists = $wpdb->get_var($wpdb->prepare("SELECT id FROM " . self::table() . " WHERE order_id=%d AND item_id=%d AND licence=%s AND seq=%d",
                            $order->get_id(), $item_id, $l, $n));
                        if ($exists) break;   // ja estava fet
                    }
                }
        }
    }

    static function revoke_for_order($order_id)
    {
        global $wpdb;
        $wpdb->update(self::table(), ['revoked' => 1], ['order_id' => (int)$order_id]);
    }

    static function codes_of_order($order)
    {
        global $wpdb;
        return $wpdb->get_results($wpdb->prepare("SELECT code, licence, revoked FROM " . self::table() . " WHERE order_id=%d ORDER BY id", $order->get_id()));
    }

    static function email_codes($order, $sent_to_admin, $plain_text, $email = null)
    {
        if (!$order instanceof WC_Order) return;
        self::issue_for_order($order->get_id());   // (per si el correu surt abans que el ganxo de pagament)
        $rows = array_filter(self::codes_of_order($order), function ($r) { return !$r->revoked; });
        if (!$rows) return;
        $life = self::life_mode() ? self::life_code(self::norm_mail($order->get_billing_email())) : '';
        if ($plain_text) {
            echo "\n" . "panelAIR licence codes" . "\n";
            foreach ($rows as $r) echo $r->licence . ': ' . $r->code . "\n";
            echo "In the panelAIR app: \u{2699} > LICENCE, enter this e-mail address and the code. Each code works on one PC at a time.\n\n";
            if ($life !== '') echo "Lifetime code (works on any PC, without internet; in the app: \u{2699} > LICENCE > I have a lifetime code):\n" . $life . "\n\n";
            return;
        }
        echo self::codes_html($rows, $life);
    }

    static function page_codes($order)
    {
        if (!$order instanceof WC_Order || !$order->is_paid()) return;
        $rows = array_filter(self::codes_of_order($order), function ($r) { return !$r->revoked; });
        $life = self::life_mode() ? self::life_code(self::norm_mail($order->get_billing_email())) : '';
        if ($rows) echo self::codes_html($rows, $life);
    }

    static function codes_html($rows, $life = '')
    {
        $h = '<h2>panelAIR licence codes</h2><table cellspacing="0" cellpadding="6" border="1" style="border-collapse:collapse;margin-bottom:12px">';
        foreach ($rows as $r)
            $h .= '<tr><td><strong>' . esc_html($r->licence) . '</strong></td><td style="font-family:monospace;font-size:16px">' . esc_html($r->code) . '</td></tr>';
        $h .= '</table><p>In the panelAIR app: &#9881; &gt; LICENCE, enter the e-mail address of this order and the code. Each code works on one PC at a time: activating it on another PC moves it there.</p>';
        if ($life !== '')
            $h .= '<p><strong>Lifetime code</strong> (works on any PC, without internet; in the app: &#9881; &gt; LICENCE &gt; <em>I have a lifetime code</em>, and paste the whole code):</p>' . self::life_box($life);
        return $h;
    }

    // ── Interruptor de seguretat i codis de per vida ──────────────────────────────────────────────────────────────
    static function life_mode() { return (int)get_option('panelair_life', 0) > 0; }
    static function alive() { return (int)get_option('panelair_alive', time()); }
    /** Dia (hora de la web) en què les llicències passarien a ser de per vida si ningú no prem "I'm here". */
    static function switch_at() { return self::alive() + self::SWITCH_DAYS * DAY_IN_SECONDS; }
    static function alert_to() { $m = sanitize_email((string)get_option('panelair_alert_to', '')); return $m !== '' ? $m : get_option('admin_email'); }
    static function day($ts) { return wp_date('j M Y', $ts); }

    static function b32($bin)
    {
        $a = self::B32; $out = ''; $buf = 0; $bits = 0;
        for ($i = 0, $n = strlen($bin); $i < $n; $i++) {
            $buf = ($buf << 8) | ord($bin[$i]); $bits += 8;
            while ($bits >= 5) { $bits -= 5; $out .= $a[($buf >> $bits) & 31]; }
            $buf &= (1 << $bits) - 1;
        }
        if ($bits > 0) $out .= $a[($buf << (5 - $bits)) & 31];
        return $out;
    }

    /**
     * Codi de per vida d'un correu: PANELAIR-LIFE- + base32(JSON + signatura RSA-SHA256). El JSON diu les llicències
     * vàlides (no desactivades) d'aquest correu. No porta cap PC ni cap data de caducitat: l'app el comprova sola, sense
     * internet, amb la clau pública. Base32 (A-Z, 2-7): no importa si es copia en majúscules, minúscules o tallat en línies.
     */
    static function life_code($email)
    {
        global $wpdb;
        $email = self::norm_mail($email);
        if ($email === '') return '';
        $lics = $wpdb->get_col($wpdb->prepare("SELECT DISTINCT licence FROM " . self::table() . " WHERE email=%s AND revoked=0", $email));
        $lics = array_values(array_intersect(self::LICENCES, (array)$lics));
        if (!$lics) return '';
        $payload = wp_json_encode(['v' => 1, 't' => 'life', 'email' => $email, 'lic' => $lics, 'time' => time()]);
        $sig = '';
        if (!openssl_sign($payload, $sig, self::key(), OPENSSL_ALGO_SHA256)) return '';
        return self::LIFE_PREFIX . self::b32($payload . $sig);
    }

    static function life_box($code)
    {
        return '<div style="font-family:Consolas,Menlo,monospace;font-size:13px;line-height:1.5;word-break:break-all;overflow-wrap:anywhere;background:#f3f4f6;border:1px solid #d0d4d9;padding:12px;margin:8px 0 14px">' . esc_html($code) . '</div>';
    }

    /** Si fa SWITCH_DAYS dies que ningú no ha premut "I'm here" (i hi ha algun codi), les llicències passen a ser de per vida. */
    static function check_switch()
    {
        global $wpdb;
        if (self::life_mode() || time() < self::switch_at()) return;
        if (!(int)$wpdb->get_var("SELECT COUNT(*) FROM " . self::table() . " WHERE revoked=0")) return;   // (encara no hi ha clients)
        update_option('panelair_life', time(), false);
        self::mail_alert('panelAIR: les llicències ja són de per vida',
            '<p>Ningú no ha premut <strong>I\'m here</strong> en ' . self::SWITCH_DAYS . ' dies. Des d\'avui totes les llicències de panelAIR són de per vida.</p>'
          . '<p>Cada client rep ara un correu amb el seu codi de per vida (uns quants cada hora), i l\'app el recull sola el pròxim cop que es connecta.</p>'
          . '<p>Si ha estat un error, a WooCommerce › panelAIR licences hi ha el botó <strong>Back to normal</strong>: les noves llicències tornen a ser normals, però els codis de per vida ja enviats continuen valent per sempre.</p>');
        wp_schedule_single_event(time() + 5, 'panelair_tick');   // (els correus als clients, de seguida, fora d'aquesta consulta)
    }

    /** Cada hora: avisos a l'adreça d'avisos, canvi a per vida i, en mode per vida, els correus als clients. */
    static function tick($batch = self::LIFE_BATCH)
    {
        update_option('panelair_tick_ran', time(), false);
        self::check_switch();
        if (self::life_mode()) { self::send_life_batch($batch); return; }
        $since = time() - self::alive();
        $today = wp_date('Y-m-d');
        $link  = '<p><a href="' . esc_url(self::admin_url_page()) . '">' . esc_html(self::admin_url_page()) . '</a></p>';
        if ($since >= self::DAILY_DAYS * DAY_IN_SECONDS) {
            if (get_option('panelair_daily_day') === $today) return;
            update_option('panelair_daily_day', $today, false);
            $left = max(0, (int)ceil((self::switch_at() - time()) / DAY_IN_SECONDS));
            self::mail_alert('URGENT panelAIR: ' . $left . ' dies perquè les llicències passin a ser de per vida',
                '<p>Fa ' . (int)floor($since / DAY_IN_SECONDS) . ' dies que ningú no prem <strong>I\'m here</strong>.</p>'
              . '<p>Entra al WordPress, a WooCommerce › panelAIR licences, i prem <strong>I\'m here</strong>:</p>' . $link
              . '<p>Si ningú no el prem, el <strong>' . esc_html(self::day(self::switch_at())) . '</strong> totes les llicències de panelAIR passaran a ser de per vida, i això no es pot desfer.</p>');
        } elseif (wp_date('N') === '1' && get_option('panelair_weekly_day') !== $today) {
            update_option('panelair_weekly_day', $today, false);
            self::mail_alert('panelAIR: confirma que segueixes al capdavant de SFS',
                '<p>Com cada dilluns: entra al WordPress, a WooCommerce › panelAIR licences, i prem <strong>I\'m here</strong>:</p>' . $link
              . '<p>Si ningú no el prem en ' . self::SWITCH_DAYS . ' dies (fins al ' . esc_html(self::day(self::switch_at())) . '), totes les llicències de panelAIR passaran a ser de per vida. A partir de ' . self::DAILY_DAYS . ' dies sense resposta, aquest avís arriba cada dia.</p>');
        }
    }

    static function mail_alert($subject, $html)
    {
        $ok = wp_mail(self::alert_to(), $subject, $html . '<p style="color:#777">(panelAIR Licences, ' . esc_html(home_url()) . ')</p>', ['Content-Type: text/html; charset=UTF-8']);
        if ($ok) update_option('panelair_alert_ok', time(), false);
        return $ok;
    }

    /** El correu de per vida d'un client. */
    static function life_mail($email, $code)
    {
        global $wpdb;
        $lics = $wpdb->get_col($wpdb->prepare("SELECT DISTINCT licence FROM " . self::table() . " WHERE email=%s AND revoked=0", $email));
        $html = '<p>Hello,</p>'
              . '<p>Your panelAIR licence (<strong>' . esc_html(implode(', ', array_intersect(self::LICENCES, (array)$lics))) . '</strong>, e-mail address ' . esc_html($email) . ') is now a <strong>lifetime licence</strong>: it works on any PC, without internet, forever.</p>'
              . '<p>The panelAIR App on your PC picks it up by itself the next time it connects to the internet.</p>'
              . '<p><strong>Keep this e-mail.</strong> On a new PC, open &#9881; &gt; LICENCE &gt; <em>I have a lifetime code</em> in the panelAIR App and paste this whole code:</p>'
              . self::life_box($code)
              . '<p>Sim Flight Services</p>';
        return wp_mail($email, 'Your panelAIR licence is now a lifetime licence', $html, ['Content-Type: text/html; charset=UTF-8']);
    }

    /** Mode per vida: envia el codi de per vida als correus que encara no l'han rebut (si un correu falla, es torna a provar
     *  a la passada següent, fins a 10 cops). Un client que compra més tard també el rep. */
    static function send_life_batch($batch = self::LIFE_BATCH)
    {
        global $wpdb;
        if (function_exists('set_time_limit')) @set_time_limit(300);
        $mails = $wpdb->get_col($wpdb->prepare(
            "SELECT email FROM " . self::table() . " WHERE revoked=0 AND life_sent IS NULL AND life_tries < 10 GROUP BY email ORDER BY MAX(life_tries), MIN(id) LIMIT %d", (int)$batch));
        foreach ($mails as $m) {
            $code = self::life_code($m);
            $ok   = $code !== '' && self::life_mail($m, $code);
            if ($ok) $wpdb->query($wpdb->prepare("UPDATE " . self::table() . " SET life_sent=%s WHERE email=%s AND life_sent IS NULL", current_time('mysql', true), $m));
            else     $wpdb->query($wpdb->prepare("UPDATE " . self::table() . " SET life_tries=life_tries+1 WHERE email=%s AND life_sent IS NULL", $m));
        }
    }

    // ── API de l'app ──────────────────────────────────────────────────────────────────────────────────────────────
    static function rest()
    {
        register_rest_route('panelair/v1', '/status', [
            'methods'             => 'POST',
            'callback'            => [__CLASS__, 'api_status'],
            'permission_callback' => '__return_true',
        ]);
    }

    /**
     * Entrada (JSON): email, machine (id del PC, de 16 a 64 caràcters), nonce, codes (els codis que té l'app),
     * activate (els codis a moure a aquest PC). Sortida: payload (JSON en base64) + sig (RSA-SHA256 del payload, base64).
     * Estat de cada codi: ok (actiu en aquest PC), other_pc (actiu en un altre), revoked, unknown (no existeix o no és
     * d'aquest correu).
     */
    static function api_status(WP_REST_Request $req)
    {
        global $wpdb;
        $ip = isset($_SERVER['REMOTE_ADDR']) ? $_SERVER['REMOTE_ADDR'] : '';
        $rk = 'panelair_rl_' . md5($ip);
        $n  = (int)get_transient($rk);
        if ($n >= self::RATE_MAX) return new WP_REST_Response(['error' => 'too_many_requests'], 429);
        set_transient($rk, $n + 1, 10 * MINUTE_IN_SECONDS);

        $email   = self::norm_mail($req->get_param('email'));
        $machine = preg_replace('/[^A-Za-z0-9]/', '', (string)$req->get_param('machine'));
        $nonce   = substr(preg_replace('/[^A-Za-z0-9]/', '', (string)$req->get_param('nonce')), 0, 64);
        $codes   = array_slice(array_unique(array_map([__CLASS__, 'norm_code'], (array)$req->get_param('codes'))), 0, 16);
        $act     = array_map([__CLASS__, 'norm_code'], (array)$req->get_param('activate'));
        if ($email === '' || strlen($machine) < 16 || strlen($machine) > 64)
            return new WP_REST_Response(['error' => 'bad_request'], 400);

        $now = current_time('mysql', true);
        $out = [];
        foreach ($codes as $code) {
            if ($code === '') continue;
            $r = $wpdb->get_row($wpdb->prepare("SELECT * FROM " . self::table() . " WHERE code=%s", $code));
            if (!$r || $r->email !== $email) { $out[] = ['code' => $code, 'licence' => '', 'state' => 'unknown']; continue; }
            if ($r->revoked) { $out[] = ['code' => $code, 'licence' => $r->licence, 'state' => 'revoked']; continue; }
            if (in_array($code, $act, true) && $r->machine !== $machine) {
                $wpdb->update(self::table(), [
                    'machine' => $machine, 'activated' => $now,
                    'moves'   => (int)$r->moves + ($r->machine !== '' ? 1 : 0),
                ], ['id' => $r->id]);
                $r->machine = $machine;
            }
            if ($r->machine === $machine) {
                $wpdb->update(self::table(), ['last_seen' => $now], ['id' => $r->id]);
                $out[] = ['code' => $code, 'licence' => $r->licence, 'state' => 'ok'];
            } else {
                $out[] = ['code' => $code, 'licence' => $r->licence, 'state' => 'other_pc'];
            }
        }

        $data = ['email' => $email, 'machine' => $machine, 'nonce' => $nonce, 'time' => time(), 'codes' => $out];
        // mode per vida: també el codi de per vida d'aquest correu (només si l'app ha ensenyat algun codi bo d'aquest correu:
        // saber el correu d'algú no n'hi ha prou)
        // si les passades de cada hora no corren (WP-Cron aturat), aquesta consulta en fa una de petita (com a molt 3 correus)
        if (time() - (int)get_option('panelair_tick_ran', 0) > 2 * HOUR_IN_SECONDS) self::tick(3);
        else self::check_switch();
        if (self::life_mode()) {
            $known = array_filter($out, function ($o) { return $o['state'] !== 'unknown'; });
            if ($known) { $life = self::life_code($email); if ($life !== '') $data['life'] = $life; }
        }
        $payload = wp_json_encode($data);
        $sig = '';
        if (!openssl_sign($payload, $sig, self::key(), OPENSSL_ALGO_SHA256))
            return new WP_REST_Response(['error' => 'server_key'], 500);
        return new WP_REST_Response(['payload' => base64_encode($payload), 'sig' => base64_encode($sig)], 200);
    }

    // ── Administració (WooCommerce > panelAIR licences) ───────────────────────────────────────────────────────────
    static function admin_menu()
    {
        add_submenu_page('woocommerce', 'panelAIR licences', 'panelAIR licences', 'manage_woocommerce', 'panelair-licences', [__CLASS__, 'admin_page']);
    }

    static function admin_url_page($args = []) { return add_query_arg(array_merge(['page' => 'panelair-licences'], $args), admin_url('admin.php')); }

    static function admin_page()
    {
        global $wpdb;
        if (!current_user_can('manage_woocommerce')) return;
        $map      = get_option(self::OPT_MAP, []);
        $products = wc_get_products(['limit' => -1, 'status' => ['publish', 'private', 'draft'], 'orderby' => 'title', 'order' => 'ASC']);
        $q        = isset($_GET['q']) ? sanitize_text_field(wp_unslash($_GET['q'])) : '';

        echo '<div class="wrap"><h1>panelAIR licences</h1>';
        if (isset($_GET['done'])) echo '<div class="notice notice-success"><p>' . esc_html(sanitize_text_field(wp_unslash($_GET['done']))) . '</p></div>';

        // 0) interruptor de seguretat
        self::check_switch();
        $form = function ($do, $label, $primary = false, $confirm = '') {
            return '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '" style="display:inline-block;margin:0 8px 8px 0"'
                 . ($confirm !== '' ? ' onsubmit="return confirm(' . esc_attr(wp_json_encode($confirm)) . ')"' : '') . '>'
                 . wp_nonce_field('panelair_action', '_wpnonce', true, false)
                 . '<input type="hidden" name="action" value="panelair_action"><input type="hidden" name="do" value="' . esc_attr($do) . '">'
                 . get_submit_button($label, $primary ? 'primary large' : 'secondary', 'submit', false) . '</form>';
        };
        echo '<h2>0. Safety switch</h2>';
        if (self::life_mode()) {
            $all  = (int)$wpdb->get_var("SELECT COUNT(DISTINCT email) FROM " . self::table() . " WHERE revoked=0");
            $sent = (int)$wpdb->get_var("SELECT COUNT(DISTINCT email) FROM " . self::table() . " WHERE revoked=0 AND life_sent IS NOT NULL");
            echo '<div class="notice notice-warning inline" style="padding:12px"><p style="font-size:15px"><strong>LIFETIME MODE since ' . esc_html(self::day((int)get_option('panelair_life'))) . '.</strong> '
               . 'All licences are lifetime licences. Lifetime codes e-mailed: ' . $sent . ' of ' . $all . ' customers (a few every hour). The app also picks the code up by itself.</p>'
               . '<p><strong>Back to normal</strong>: new licences work as before again. Lifetime codes already sent keep working forever (this cannot be undone).</p>'
               . $form('back', 'Back to normal', false, 'Back to normal mode? Lifetime codes already sent keep working forever.') . '</div>';
        } else {
            $since = (int)floor((time() - self::alive()) / DAY_IN_SECONDS);
            echo '<p style="font-size:14px">Every Monday an e-mail goes to <strong>' . esc_html(self::alert_to()) . '</strong>: press <strong>I\'m here</strong> to confirm someone is running SFS. '
               . 'After ' . self::DAILY_DAYS . ' days without it the e-mail comes every day. After ' . self::SWITCH_DAYS . ' days, every licence becomes a lifetime licence: each customer gets a lifetime code by e-mail (any PC, no internet, forever).</p>';
            echo '<p style="font-size:14px">Last confirmation: <strong>' . esc_html(self::day(self::alive())) . '</strong> (' . $since . ' days ago). '
               . 'Without a new one, licences become lifetime on <strong style="color:' . ($since >= self::DAILY_DAYS ? '#b32d2e' : 'inherit') . '">' . esc_html(self::day(self::switch_at())) . '</strong>.</p>';
            echo $form('alive', "I'm here", true);
        }
        $ok = (int)get_option('panelair_alert_ok', 0);
        echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '" style="margin:6px 0 4px">';
        wp_nonce_field('panelair_action');
        echo '<input type="hidden" name="action" value="panelair_action"><input type="hidden" name="do" value="alert_to">'
           . 'Alert e-mail address <input type="email" name="alert_to" value="' . esc_attr(self::alert_to()) . '" required style="width:260px"> ';
        submit_button('Save', 'secondary', 'submit', false);
        echo '</form>';
        echo $form('test', 'Send me a test e-mail');
        echo '<p class="description">Last alert e-mail sent: ' . ($ok ? esc_html(wp_date('j M Y H:i', $ok)) : 'none yet') . '. '
           . 'Hourly check last ran: ' . ((int)get_option('panelair_tick_ran', 0) ? esc_html(wp_date('j M Y H:i', (int)get_option('panelair_tick_ran'))) : 'never') . '.</p>';

        // 1) quins productes donen cada llicència
        echo '<h2>1. Products that give each licence</h2><p>When an order with these products is paid, the customer gets one code per licence (and per unit) by e-mail.</p>';
        echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">';
        wp_nonce_field('panelair_save');
        echo '<input type="hidden" name="action" value="panelair_save"><table class="form-table">';
        foreach (self::LICENCES as $l) {
            $sel = array_map('intval', isset($map[$l]) ? (array)$map[$l] : []);
            echo '<tr><th>' . esc_html($l) . '</th><td><select name="map[' . esc_attr($l) . '][]" multiple size="6" style="min-width:420px">';
            foreach ($products as $p)
                echo '<option value="' . (int)$p->get_id() . '"' . (in_array($p->get_id(), $sel, true) ? ' selected' : '') . '>' . esc_html($p->get_name()) . ' (#' . (int)$p->get_id() . ')</option>';
            echo '</select><p class="description">Ctrl + click to choose several.</p></td></tr>';
        }
        echo '</table>';
        submit_button('Save');
        echo '</form>';

        // 2) crear un codi a mà (regals, proves, clients d'abans)
        echo '<h2>2. Create a code by hand</h2><form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">';
        wp_nonce_field('panelair_action');
        echo '<input type="hidden" name="action" value="panelair_action"><input type="hidden" name="do" value="create">';
        echo 'E-mail <input type="email" name="email" required style="width:260px"> Licence <select name="licence">';
        foreach (self::LICENCES as $l) echo '<option>' . esc_html($l) . '</option>';
        echo '</select> Note <input type="text" name="note" style="width:200px"> ';
        submit_button('Create', 'secondary', 'submit', false);
        echo '</form>';

        // 3) llista de codis
        echo '<h2>3. Codes</h2><form method="get"><input type="hidden" name="page" value="panelair-licences">';
        echo '<input type="search" name="q" value="' . esc_attr($q) . '" placeholder="e-mail, code or order" style="width:260px"> ';
        submit_button('Search', 'secondary', '', false);
        echo '</form>';
        $where = '';
        if ($q !== '') {
            $like  = '%' . $wpdb->esc_like($q) . '%';
            $where = $wpdb->prepare(" WHERE email LIKE %s OR code LIKE %s OR order_id = %d", $like, $like, (int)$q);
        }
        $rows = $wpdb->get_results("SELECT * FROM " . self::table() . $where . " ORDER BY id DESC LIMIT 300");
        echo '<table class="widefat striped" style="margin-top:8px"><thead><tr><th>Code</th><th>Licence</th><th>E-mail</th><th>Order</th><th>PC</th><th>Activated</th><th>Last seen</th><th>PC changes</th><th>State</th><th></th></tr></thead><tbody>';
        foreach ($rows as $r) {
            $o     = $r->order_id ? wc_get_order((int)$r->order_id) : null;
            $order = $o ? '<a href="' . esc_url($o->get_edit_order_url()) . '">#' . (int)$r->order_id . '</a>'
                        : ($r->order_id ? '#' . (int)$r->order_id : esc_html($r->note ?: 'by hand'));
            $act   = function ($do, $label) use ($r) {
                return '<a href="' . esc_url(wp_nonce_url(admin_url('admin-post.php?action=panelair_action&do=' . $do . '&id=' . (int)$r->id), 'panelair_action')) . '">' . esc_html($label) . '</a>';
            };
            $links = [$r->revoked ? $act('unrevoke', 'Enable') : $act('revoke', 'Disable')];
            if ($r->machine !== '') $links[] = $act('release', 'Free PC');
            echo '<tr><td style="font-family:monospace">' . esc_html($r->code) . '</td><td>' . esc_html($r->licence) . '</td><td>' . esc_html($r->email) . '</td><td>' . $order . '</td>'
               . '<td style="font-family:monospace">' . esc_html($r->machine !== '' ? substr($r->machine, 0, 8) : '—') . '</td>'
               . '<td>' . esc_html($r->activated ?: '—') . '</td><td>' . esc_html($r->last_seen ?: '—') . '</td><td>' . (int)$r->moves . '</td>'
               . '<td>' . ($r->revoked ? '<strong style="color:#b32d2e">disabled</strong>' : 'valid') . (!empty($r->life_sent) ? '<br><small>lifetime code e-mailed ' . esc_html($r->life_sent) . '</small>' : '') . '</td><td>' . implode(' | ', $links) . '</td></tr>';
        }
        if (!$rows) echo '<tr><td colspan="10">No codes yet.</td></tr>';
        echo '</tbody></table></div>';
    }

    static function admin_save()
    {
        if (!current_user_can('manage_woocommerce')) wp_die('No');
        check_admin_referer('panelair_save');
        $in  = isset($_POST['map']) ? (array)wp_unslash($_POST['map']) : [];
        $map = [];
        foreach (self::LICENCES as $l) $map[$l] = isset($in[$l]) ? array_values(array_filter(array_map('intval', (array)$in[$l]))) : [];
        update_option(self::OPT_MAP, $map, false);
        wp_safe_redirect(self::admin_url_page(['done' => 'Saved.']));
        exit;
    }

    static function admin_action()
    {
        global $wpdb;
        if (!current_user_can('manage_woocommerce')) wp_die('No');
        check_admin_referer('panelair_action');
        $do  = isset($_REQUEST['do']) ? sanitize_key($_REQUEST['do']) : '';
        $id  = isset($_REQUEST['id']) ? (int)$_REQUEST['id'] : 0;
        $msg = '';
        if ($do === 'create') {
            $email = self::norm_mail(isset($_POST['email']) ? sanitize_email(wp_unslash($_POST['email'])) : '');
            $lic   = isset($_POST['licence']) ? sanitize_text_field(wp_unslash($_POST['licence'])) : '';
            $note  = isset($_POST['note']) ? sanitize_text_field(wp_unslash($_POST['note'])) : '';
            if ($email !== '' && in_array($lic, self::LICENCES, true)) {
                $seq  = (int)$wpdb->get_var("SELECT COUNT(*) FROM " . self::table() . " WHERE order_id=0");
                $code = self::new_code($lic);
                $wpdb->insert(self::table(), ['code' => $code, 'licence' => $lic, 'email' => $email, 'order_id' => 0, 'item_id' => 0,
                                              'seq' => $seq + 1, 'created' => current_time('mysql', true), 'note' => $note]);
                $msg = "Created $lic for $email: $code";
            }
        } elseif ($id && $do === 'revoke')   { $wpdb->update(self::table(), ['revoked' => 1], ['id' => $id]); $msg = 'Disabled.'; }
        elseif ($id && $do === 'unrevoke')   { $wpdb->update(self::table(), ['revoked' => 0], ['id' => $id]); $msg = 'Enabled.'; }
        elseif ($id && $do === 'release')    { $wpdb->update(self::table(), ['machine' => ''], ['id' => $id]); $msg = 'PC freed.'; }
        elseif ($do === 'alive' && !self::life_mode()) {
            update_option('panelair_alive', time(), false);
            delete_option('panelair_daily_day');
            $msg = "Thank you. Next deadline: " . self::day(self::switch_at()) . '.';
        } elseif ($do === 'back' && self::life_mode()) {
            update_option('panelair_life', 0, false);
            update_option('panelair_alive', time(), false);
            delete_option('panelair_daily_day');
            // (si un dia torna a passar, cada client rebrà un codi nou amb totes les llicències que tingui llavors)
            $wpdb->query("UPDATE " . self::table() . " SET life_sent=NULL, life_tries=0");
            $msg = 'Back to normal mode. Lifetime codes already sent keep working.';
        } elseif ($do === 'alert_to') {
            $m = isset($_POST['alert_to']) ? sanitize_email(wp_unslash($_POST['alert_to'])) : '';
            if ($m !== '') { update_option('panelair_alert_to', $m, false); $msg = 'Alert e-mail address saved.'; }
        } elseif ($do === 'test') {
            $a = self::mail_alert('panelAIR: correu de prova', '<p>Això és una prova de l\'interruptor de seguretat de panelAIR. Si el reps, els avisos de cada dilluns arribaran bé.</p>');
            $code = self::life_code(self::alert_to());
            $b = self::life_mail(self::alert_to(), $code !== '' ? $code : self::LIFE_PREFIX . '(SAMPLE - THIS ADDRESS HAS NO LICENCE)');
            $msg = ($a && $b) ? 'Two test e-mails sent to ' . self::alert_to() . ': the alert and a sample of the lifetime e-mail.' : 'The web could not send the e-mail: check WP Mail SMTP.';
        }
        wp_safe_redirect(self::admin_url_page(['done' => $msg]));
        exit;
    }
}

PanelAirLicences::init();

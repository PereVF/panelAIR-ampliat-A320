<?php
/**
 * Plugin Name: panelAIR Licences
 * Description: Llicències de l'app panelAIR (G1000 i A320; abans eren 4: GA-1000, MAIN-32, OVH-32 i PED-32). En pagar una comanda genera un codi per llicència, l'envia al correu de la comanda i el mostra al compte del client. L'app l'activa amb el correu i el codi; cada codi val per a un sol PC (activar-lo en un PC nou bloqueja l'anterior). Interruptor de seguretat: si en 28 dies ningú no prem "I'm here", la web diu a les apps que les llicències són de per vida (fins que algú el torna a prémer); i cada dia deixa a GitHub una nota "estic viva": si la web desapareix, les apps ho veuen i també passen a per vida.
 * Version: 1.2.0
 * Requires PHP: 7.4
 * Requires Plugins: woocommerce
 * Author: Sim Flight Services
 */

// (Pere 2026-12-29) Un sol codi per llicència, sempre el mateix. Perquè cap client perdi mai la llicència si a SFS (Pere és
// l'únic que hi treballa) li passa alguna cosa:
//  · Cada dilluns s'envia un correu a l'adreça d'avisos perquè algú entri a la web i premi "I'm here" (cal haver entrat al
//    WordPress: un enllaç del correu sol no confirma res). Si passen 8 dies sense confirmar, el correu surt cada dia. Si en
//    passen 28, la web respon a cada app "per vida" (l'app ho guarda i ja no necessita internet). Quan algú torna a prémer
//    "I'm here", la web torna a respondre "14 dies" i cada app hi torna el pròxim cop que es connecta.
//  · Cada dia la web deixa a GitHub (repositori públic) una nota signada "estic viva" amb la data. Si la web desapareix, la
//    nota es queda vella: una app que no pot parlar amb la web però veu a GitHub que la nota té 7 dies o més, passa a per
//    vida. (Bloquejar només la web no serveix: la nota és nova i l'app continua amb els 14 dies.)
//  · Cada codi porta una comprovació lligada al correu (els 4 últims caràcters): sense la web, l'app sap si és de veritat.

if (!defined('ABSPATH')) exit;

final class PanelAirLicences
{
    const VERSION   = '1.2.0';
    const LICENCES  = ['G1000', 'A320'];   // (Pere 2026-12-24: només 2 llicències)
    // prefix de cada codi (així el client i tu veieu de quina llicència és)
    const PREFIX    = ['G1000' => 'G100', 'A320' => 'A320'];
    const ALPHABET  = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';   // sense 0/O, 1/I
    const OPT_MAP   = 'panelair_products';                    // [llicència => [id de producte, ...]]
    const RATE_MAX  = 30;                                     // consultes de l'app per IP cada 10 minuts
    // interruptor de seguretat
    const SWITCH_DAYS = 28;                                   // dies sense "I'm here": les llicències passen a ser de per vida
    const DAILY_DAYS  = 8;                                    // dies sense "I'm here": l'avís surt cada dia
    const NOTE_FILE   = 'panelair-alive.json';               // la nota de GitHub (l'app la llegeix a raw.githubusercontent.com/<repo>/main/)

    static function table() { global $wpdb; return $wpdb->prefix . 'panelair_licences'; }

    static function init()
    {
        register_activation_hook(__FILE__, [__CLASS__, 'install']);
        register_deactivation_hook(__FILE__, function () { wp_clear_scheduled_hook('panelair_tick'); });
        // interruptor de seguretat: una passada cada hora (avisos, canvi a per vida, nota de GitHub)
        add_action('panelair_tick', function () { self::tick(); });   // (WordPress hi passaria un argument buit)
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

    /**
     * Codi nou: PREFIX-XXXX-XXXX-XXXX-CCCC (24 caràcters). CCCC és la comprovació (code_check): lliga el codi al correu i
     * l'app la pot comprovar sense la web.
     */
    static function new_code($licence, $email)
    {
        $a = self::ALPHABET; $s = '';
        for ($i = 0; $i < 12; $i++) $s .= $a[random_int(0, strlen($a) - 1)];
        $body = self::PREFIX[$licence] . '-' . substr($s, 0, 4) . '-' . substr($s, 4, 4) . '-' . substr($s, 8, 4);
        return $body . '-' . self::code_check($email, $body);
    }

    /** Comprovació d'un codi (igual que CodeLicence de l'app, Licence.cs): HMAC-SHA256 de correu + "|" + PREFIX-XXXX-XXXX-XXXX,
     *  amb clau = SHA-256 de "panelAIR-code|" + la clau pública (sense capçaleres ni espais); 20 bits, 4 lletres. */
    static function code_check($email, $body)
    {
        static $key = null;
        if ($key === null) {
            $pub = openssl_pkey_get_details(self::key())['key'];
            $key = hash('sha256', 'panelAIR-code|' . preg_replace('/-----[^-]+-----|\s+/', '', $pub), true);
        }
        $h = hash_hmac('sha256', self::norm_mail($email) . '|' . $body, $key, true);
        $v = (ord($h[0]) << 16) | (ord($h[1]) << 8) | ord($h[2]);
        $out = '';
        foreach ([19, 14, 9, 4] as $sh) $out .= self::ALPHABET[($v >> $sh) & 31];
        return $out;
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
                            self::new_code($l, $email), $l, $email, $order->get_id(), $item_id, $n, current_time('mysql', true)));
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
        if ($plain_text) {
            echo "\n" . "panelAIR licence codes" . "\n";
            foreach ($rows as $r) echo $r->licence . ': ' . $r->code . "\n";
            echo "In the panelAIR app: \u{2699} > LICENCE, enter this e-mail address and the code. Each code works on one PC at a time.\n\n";
            return;
        }
        echo self::codes_html($rows);
    }

    static function page_codes($order)
    {
        if (!$order instanceof WC_Order || !$order->is_paid()) return;
        $rows = array_filter(self::codes_of_order($order), function ($r) { return !$r->revoked; });
        if ($rows) echo self::codes_html($rows);
    }

    static function codes_html($rows)
    {
        $h = '<h2>panelAIR licence codes</h2><table cellspacing="0" cellpadding="6" border="1" style="border-collapse:collapse;margin-bottom:12px">';
        foreach ($rows as $r)
            $h .= '<tr><td><strong>' . esc_html($r->licence) . '</strong></td><td style="font-family:monospace;font-size:16px">' . esc_html($r->code) . '</td></tr>';
        $h .= '</table><p>In the panelAIR app: &#9881; &gt; LICENCE, enter the e-mail address of this order and the code. Each code works on one PC at a time: activating it on another PC moves it there.</p>';
        return $h;
    }

    // ── Interruptor de seguretat i codis de per vida ──────────────────────────────────────────────────────────────
    static function life_mode() { return (int)get_option('panelair_life', 0) > 0; }
    static function alive() { return (int)get_option('panelair_alive', time()); }
    /** Dia (hora de la web) en què les llicències passarien a ser de per vida si ningú no prem "I'm here". */
    static function switch_at() { return self::alive() + self::SWITCH_DAYS * DAY_IN_SECONDS; }
    static function alert_to() { $m = sanitize_email((string)get_option('panelair_alert_to', '')); return $m !== '' ? $m : get_option('admin_email'); }
    static function day($ts) { return wp_date('j M Y', $ts); }

    /** Si fa SWITCH_DAYS dies que ningú no ha premut "I'm here" (i hi ha algun codi), la web passa a dir "per vida". */
    static function check_switch()
    {
        global $wpdb;
        if (self::life_mode() || time() < self::switch_at()) return;
        if (!(int)$wpdb->get_var("SELECT COUNT(*) FROM " . self::table() . " WHERE revoked=0")) return;   // (encara no hi ha clients)
        update_option('panelair_life', time(), false);
        update_option('panelair_gh_due', 1, false);   // (la nota ha de dir 'per vida' ja, no l'endemà)
        self::mail_alert('panelAIR: les llicències ja són de per vida',
            '<p>Ningú no ha premut <strong>I\'m here</strong> en ' . self::SWITCH_DAYS . ' dies. Des d\'avui la web diu a cada app panelAIR que la seva llicència és de per vida: l\'app ho guarda el pròxim cop que es connecta i ja no necessita internet.</p>'
          . '<p>Quan algú torni a prémer <strong>I\'m here</strong> (WooCommerce › panelAIR licences), tot torna a ser normal: cada app torna a necessitar internet cada 14 dies a partir del pròxim cop que es connecti.</p>');
        wp_schedule_single_event(time() + 5, 'panelair_tick');   // (la nota de GitHub, de seguida, fora d'aquesta consulta)
    }

    /** Cada hora: canvi a per vida, nota de GitHub (un cop al dia) i avisos a l'adreça d'avisos. */
    static function tick($push = true)
    {
        update_option('panelair_tick_ran', time(), false);
        self::check_switch();
        if ($push) self::push_note();
        $since = time() - self::alive();
        $today = wp_date('Y-m-d');
        $link  = '<p><a href="' . esc_url(self::admin_url_page()) . '">' . esc_html(self::admin_url_page()) . '</a></p>';
        $gh    = self::note_problem() !== '' ? '<p style="color:#b32d2e"><strong>Atenció:</strong> ' . esc_html(self::note_problem()) . '</p>' : '';
        if (self::life_mode()) {
            // (per vida: un recordatori cada dilluns)
            if (wp_date('N') !== '1' || get_option('panelair_weekly_day') === $today) return;
            update_option('panelair_weekly_day', $today, false);
            self::mail_alert('panelAIR: les llicències són de per vida des del ' . self::day((int)get_option('panelair_life')),
                '<p>Ningú no ha premut <strong>I\'m here</strong> i la web diu a les apps que les llicències són de per vida.</p>'
              . '<p>Per tornar a la normalitat, entra al WordPress, a WooCommerce › panelAIR licences, i prem <strong>I\'m here</strong>:</p>' . $link . $gh);
            return;
        }
        if ($since >= self::DAILY_DAYS * DAY_IN_SECONDS) {
            if (get_option('panelair_daily_day') === $today) return;
            update_option('panelair_daily_day', $today, false);
            $left = max(0, (int)ceil((self::switch_at() - time()) / DAY_IN_SECONDS));
            self::mail_alert('URGENT panelAIR: ' . $left . ' dies perquè les llicències passin a ser de per vida',
                '<p>Fa ' . (int)floor($since / DAY_IN_SECONDS) . ' dies que ningú no prem <strong>I\'m here</strong>.</p>'
              . '<p>Entra al WordPress, a WooCommerce › panelAIR licences, i prem <strong>I\'m here</strong>:</p>' . $link
              . '<p>Si ningú no el prem, el <strong>' . esc_html(self::day(self::switch_at())) . '</strong> la web dirà a totes les apps panelAIR que les llicències són de per vida (fins que algú torni a prémer <strong>I\'m here</strong>).</p>' . $gh);
        } elseif (wp_date('N') === '1' && get_option('panelair_weekly_day') !== $today) {
            update_option('panelair_weekly_day', $today, false);
            self::mail_alert('panelAIR: confirma que segueixes al capdavant de SFS',
                '<p>Com cada dilluns: entra al WordPress, a WooCommerce › panelAIR licences, i prem <strong>I\'m here</strong>:</p>' . $link
              . '<p>Si ningú no el prem en ' . self::SWITCH_DAYS . ' dies (fins al ' . esc_html(self::day(self::switch_at())) . '), la web dirà a totes les apps panelAIR que les llicències són de per vida. A partir de ' . self::DAILY_DAYS . ' dies sense resposta, aquest avís arriba cada dia.</p>' . $gh);
        } elseif ($gh !== '' && get_option('panelair_ghmail_day') !== $today && time() - (int)get_option('panelair_gh_ok', 0) > 2 * DAY_IN_SECONDS) {
            // (la nota de GitHub fa 2 dies que no s'actualitza: un avís al dia)
            update_option('panelair_ghmail_day', $today, false);
            self::mail_alert('panelAIR: la nota de GitHub no s\'actualitza', $gh . '<p>Mira-ho a WooCommerce › panelAIR licences (apartat GitHub):</p>' . $link);
        }
    }

    static function mail_alert($subject, $html)
    {
        $ok = wp_mail(self::alert_to(), $subject, $html . '<p style="color:#777">(panelAIR Licences, ' . esc_html(home_url()) . ')</p>', ['Content-Type: text/html; charset=UTF-8']);
        if ($ok) update_option('panelair_alert_ok', time(), false);
        return $ok;
    }

    // ── Nota "estic viva" a GitHub ────────────────────────────────────────────────────────────────────────────────
    static function gh_repo()  { return (string)get_option('panelair_gh_repo', ''); }
    static function gh_token() { return (string)get_option('panelair_gh_token', ''); }
    static function gh_api()   { return apply_filters('panelair_gh_api', 'https://api.github.com'); }   // (proves: un servidor local)

    /** Què no va amb la nota de GitHub ('' si tot va bé). */
    static function note_problem()
    {
        if (self::gh_repo() === '' || self::gh_token() === '') return 'La nota de GitHub no està configurada: sense ella, qui bloquegi la web al seu PC podria tenir la llicència de per vida.';
        $ok = (int)get_option('panelair_gh_ok', 0);
        if (time() - $ok > 2 * DAY_IN_SECONDS)
            return 'La nota de GitHub no s\'actualitza des de ' . ($ok ? self::day($ok) : 'mai') . ' (' . (string)get_option('panelair_gh_err', '') . '). Si passen 7 dies, les apps que no puguin parlar amb la web passaran a per vida.';
        return '';
    }

    /** La nota: {"payload": base64(JSON), "sig": base64(RSA-SHA256)}, JSON = {"v":1,"t":"alive","time":..,"life":0|1}. */
    static function note_json()
    {
        $payload = wp_json_encode(['v' => 1, 't' => 'alive', 'time' => time(), 'life' => self::life_mode() ? 1 : 0]);
        $sig = '';
        if (!openssl_sign($payload, $sig, self::key(), OPENSSL_ALGO_SHA256)) return '';
        return wp_json_encode(['payload' => base64_encode($payload), 'sig' => base64_encode($sig)]);
    }

    /** Puja la nota a GitHub (un cop cada 20 hores; $force: ara). Desa l'hora de l'última bona (panelair_gh_ok) o l'error. */
    static function push_note($force = false)
    {
        $repo = self::gh_repo(); $tok = self::gh_token();
        if ($repo === '' || $tok === '') { update_option('panelair_gh_err', 'not set up', false); return false; }
        if (!$force && !get_option('panelair_gh_due') && time() - (int)get_option('panelair_gh_ok', 0) < 20 * HOUR_IN_SECONDS) return true;
        $json = self::note_json();
        if ($json === '') { update_option('panelair_gh_err', 'server key', false); return false; }
        $url  = self::gh_api() . '/repos/' . $repo . '/contents/' . self::NOTE_FILE;
        $head = ['Authorization' => 'Bearer ' . $tok, 'Accept' => 'application/vnd.github+json', 'User-Agent' => 'panelAIR-Licences', 'X-GitHub-Api-Version' => '2022-11-28'];
        // (per canviar un fitxer cal el seu "sha" actual)
        $sha = '';
        $r = wp_remote_get($url . '?ref=main', ['headers' => $head, 'timeout' => 20]);
        if (!is_wp_error($r) && wp_remote_retrieve_response_code($r) === 200) {
            $j = json_decode(wp_remote_retrieve_body($r), true);
            $sha = is_array($j) && isset($j['sha']) ? (string)$j['sha'] : '';
        }
        $body = ['message' => 'alive ' . gmdate('Y-m-d H:i'), 'content' => base64_encode($json), 'branch' => 'main'];
        if ($sha !== '') $body['sha'] = $sha;
        $r = wp_remote_request($url, ['method' => 'PUT', 'headers' => $head + ['Content-Type' => 'application/json'], 'body' => wp_json_encode($body), 'timeout' => 20]);
        $code = is_wp_error($r) ? 0 : (int)wp_remote_retrieve_response_code($r);
        if ($code === 200 || $code === 201) { update_option('panelair_gh_ok', time(), false); update_option('panelair_gh_err', '', false); delete_option('panelair_gh_due'); return true; }
        $err = is_wp_error($r) ? $r->get_error_message() : ('GitHub ' . $code . ': ' . substr(wp_strip_all_tags(wp_remote_retrieve_body($r)), 0, 160));
        update_option('panelair_gh_err', $err, false);
        return false;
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
     * d'aquest correu). life: 1 si ara les llicències són de per vida (ningú no atén SFS), 0 si no (14 dies).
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

        // si les passades de cada hora no corren (WP-Cron aturat), aquesta consulta en fa una; la nota de GitHub, després
        // d'haver respost a l'app (perquè l'app no hagi d'esperar GitHub)
        if (time() - (int)get_option('panelair_tick_ran', 0) > 2 * HOUR_IN_SECONDS) {
            self::tick(false);
            add_action('shutdown', function () { if (function_exists('fastcgi_finish_request')) fastcgi_finish_request(); self::push_note(); });
        } else self::check_switch();
        $data = ['email' => $email, 'machine' => $machine, 'nonce' => $nonce, 'time' => time(), 'codes' => $out, 'life' => self::life_mode() ? 1 : 0];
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
            echo '<div class="notice notice-warning inline" style="padding:12px"><p style="font-size:15px"><strong>LIFETIME MODE since ' . esc_html(self::day((int)get_option('panelair_life'))) . '.</strong> '
               . 'Nobody pressed <strong>I\'m here</strong> for ' . self::SWITCH_DAYS . ' days: this web tells every panelAIR app that its licence is a lifetime licence (it keeps working without internet).</p>'
               . '<p>Press <strong>I\'m here</strong> to go back to normal: each app needs the internet every ' . 14 . ' days again from the next time it connects.</p>'
               . $form('alive', "I'm here", true) . '</div>';
        } else {
            $since = (int)floor((time() - self::alive()) / DAY_IN_SECONDS);
            echo '<p style="font-size:14px">Every Monday an e-mail goes to <strong>' . esc_html(self::alert_to()) . '</strong>: press <strong>I\'m here</strong> to confirm someone is running SFS. '
               . 'After ' . self::DAILY_DAYS . ' days without it the e-mail comes every day. After ' . self::SWITCH_DAYS . ' days, this web tells every panelAIR app that its licence is a lifetime licence, until someone presses <strong>I\'m here</strong> again.</p>';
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

        // 0b) nota de GitHub
        $p = self::note_problem();
        echo '<h3>GitHub note ("this web is alive")</h3>'
           . '<p style="font-size:14px">Every day this web writes a signed note with the date to a public GitHub repository. When an app cannot reach this web, it reads the note: if it is ' . 7 . ' days old or more (the web is gone), the app works for life. If the note is recent, the app knows this web is alive (somebody blocked it) and keeps the 14-day rule.</p>';
        echo $p !== '' ? '<div class="notice notice-error inline" style="padding:8px"><p><strong>' . esc_html($p) . '</strong></p></div>'
                       : '<p style="color:#1e8c3c"><strong>OK.</strong> Last update: ' . esc_html(wp_date('j M Y H:i', (int)get_option('panelair_gh_ok'))) . '.</p>';
        echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '" style="margin:6px 0 4px">';
        wp_nonce_field('panelair_action');
        echo '<input type="hidden" name="action" value="panelair_action"><input type="hidden" name="do" value="gh">'
           . 'Repository <input type="text" name="gh_repo" value="' . esc_attr(self::gh_repo()) . '" placeholder="owner/name" style="width:220px"> '
           . 'Token <input type="password" name="gh_token" value="" autocomplete="off" placeholder="' . (self::gh_token() !== '' ? '(saved: leave empty to keep it)' : 'GitHub token') . '" style="width:260px"> ';
        submit_button('Save', 'secondary', 'submit', false);
        echo '</form>';
        echo $form('ghpush', 'Update the GitHub note now');
        echo '<p class="description">The app reads https://raw.githubusercontent.com/<em>repository</em>/main/' . esc_html(self::NOTE_FILE) . ' (the repository name is also written in the app). Token: a GitHub token with no expiry date that can write to this repository only (contents: read and write).</p>';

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
               . '<td>' . ($r->revoked ? '<strong style="color:#b32d2e">disabled</strong>' : 'valid') . '</td><td>' . implode(' | ', $links) . '</td></tr>';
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
                $code = self::new_code($lic, $email);
                $wpdb->insert(self::table(), ['code' => $code, 'licence' => $lic, 'email' => $email, 'order_id' => 0, 'item_id' => 0,
                                              'seq' => $seq + 1, 'created' => current_time('mysql', true), 'note' => $note]);
                $msg = "Created $lic for $email: $code";
            }
        } elseif ($id && $do === 'revoke')   { $wpdb->update(self::table(), ['revoked' => 1], ['id' => $id]); $msg = 'Disabled.'; }
        elseif ($id && $do === 'unrevoke')   { $wpdb->update(self::table(), ['revoked' => 0], ['id' => $id]); $msg = 'Enabled.'; }
        elseif ($id && $do === 'release')    { $wpdb->update(self::table(), ['machine' => ''], ['id' => $id]); $msg = 'PC freed.'; }
        elseif ($do === 'alive') {
            // (també des del mode per vida: tot torna a ser normal)
            $was = self::life_mode();
            update_option('panelair_alive', time(), false);
            update_option('panelair_life', 0, false);
            delete_option('panelair_daily_day');
            self::push_note(true);   // (la nota de GitHub ha de dir que la web és viva i ja no diu "per vida")
            $msg = ($was ? 'Back to normal: each app needs the internet every 14 days again from the next time it connects. ' : 'Thank you. ')
                 . 'Next deadline: ' . self::day(self::switch_at()) . '.';
        } elseif ($do === 'alert_to') {
            $m = isset($_POST['alert_to']) ? sanitize_email(wp_unslash($_POST['alert_to'])) : '';
            if ($m !== '') { update_option('panelair_alert_to', $m, false); $msg = 'Alert e-mail address saved.'; }
        } elseif ($do === 'test') {
            $a = self::mail_alert('panelAIR: correu de prova', '<p>Això és una prova de l\'interruptor de seguretat de panelAIR. Si el reps, els avisos de cada dilluns arribaran bé.</p>');
            $msg = $a ? 'Test e-mail sent to ' . self::alert_to() . '.' : 'The web could not send the e-mail: check WP Mail SMTP.';
        } elseif ($do === 'gh') {
            $repo = isset($_POST['gh_repo']) ? trim(sanitize_text_field(wp_unslash($_POST['gh_repo']))) : '';
            $tok  = isset($_POST['gh_token']) ? trim(sanitize_text_field(wp_unslash($_POST['gh_token']))) : '';
            if ($repo !== '' && !preg_match('#^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$#', $repo)) $msg = 'The repository must be owner/name.';
            else {
                update_option('panelair_gh_repo', $repo, false);
                if ($tok !== '') update_option('panelair_gh_token', $tok, false);
                $msg = self::push_note(true) ? 'Saved. GitHub note updated.' : 'Saved, but the GitHub note could not be updated: ' . get_option('panelair_gh_err');
            }
        } elseif ($do === 'ghpush') {
            $msg = self::push_note(true) ? 'GitHub note updated.' : 'The GitHub note could not be updated: ' . get_option('panelair_gh_err');
        }
        wp_safe_redirect(self::admin_url_page(['done' => $msg]));
        exit;
    }
}

PanelAirLicences::init();

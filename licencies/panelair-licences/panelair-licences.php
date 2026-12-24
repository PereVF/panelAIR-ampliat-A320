<?php
/**
 * Plugin Name: panelAIR Licences
 * Description: Llicències de l'app panelAIR (G1000 i A320; abans eren 4: GA-1000, MAIN-32, OVH-32 i PED-32). En pagar una comanda genera un codi per llicència, l'envia al correu de la comanda i el mostra al compte del client. L'app l'activa amb el correu i el codi; cada codi val per a un sol PC (activar-lo en un PC nou bloqueja l'anterior).
 * Version: 1.0.0
 * Requires PHP: 7.4
 * Requires Plugins: woocommerce
 * Author: Sim Flight Services
 */

if (!defined('ABSPATH')) exit;

final class PanelAirLicences
{
    const VERSION   = '1.0.0';
    const LICENCES  = ['G1000', 'A320'];   // (Pere 2026-12-24: només 2 llicències)
    // prefix de cada codi (així el client i tu veieu de quina llicència és)
    const PREFIX    = ['G1000' => 'G100', 'A320' => 'A320'];
    const ALPHABET  = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';   // sense 0/O, 1/I
    const OPT_MAP   = 'panelair_products';                    // [llicència => [id de producte, ...]]
    const RATE_MAX  = 30;                                     // consultes de l'app per IP cada 10 minuts

    static function table() { global $wpdb; return $wpdb->prefix . 'panelair_licences'; }

    static function init()
    {
        register_activation_hook(__FILE__, [__CLASS__, 'install']);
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

        $payload = wp_json_encode(['email' => $email, 'machine' => $machine, 'nonce' => $nonce, 'time' => time(), 'codes' => $out]);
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
                $code = self::new_code($lic);
                $wpdb->insert(self::table(), ['code' => $code, 'licence' => $lic, 'email' => $email, 'order_id' => 0, 'item_id' => 0,
                                              'seq' => $seq + 1, 'created' => current_time('mysql', true), 'note' => $note]);
                $msg = "Created $lic for $email: $code";
            }
        } elseif ($id && $do === 'revoke')   { $wpdb->update(self::table(), ['revoked' => 1], ['id' => $id]); $msg = 'Disabled.'; }
        elseif ($id && $do === 'unrevoke')   { $wpdb->update(self::table(), ['revoked' => 0], ['id' => $id]); $msg = 'Enabled.'; }
        elseif ($id && $do === 'release')    { $wpdb->update(self::table(), ['machine' => ''], ['id' => $id]); $msg = 'PC freed.'; }
        wp_safe_redirect(self::admin_url_page(['done' => $msg]));
        exit;
    }
}

PanelAirLicences::init();

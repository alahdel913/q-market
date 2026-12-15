import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:geolocator/geolocator.dart';
import 'package:image_picker/image_picker.dart';
import 'api.dart';
import 'theme.dart';
import 'pages_login.dart';

/// سلة محلية بسيطة في الذاكرة
class Cart {
  static final Map<int, Map<String, dynamic>> items = {};
  static void add(Map<String, dynamic> p) {
    final id = p["id"] as int;
    if (items.containsKey(id)) { items[id]!["qty"] += 1; }
    else { items[id] = {"id": id, "name": p["name"], "price": p["offerPrice"] ?? p["salePrice"], "qty": 1}; }
  }
  static void setQty(int id, int qty) {
    if (qty <= 0) { items.remove(id); } else { items[id]!["qty"] = qty; }
  }
  static double get total => items.values.fold(0.0, (s, i) => s + (i["price"] as num) * (i["qty"] as num));
  static int get count => items.values.fold(0, (s, i) => s + (i["qty"] as num).toInt());
  static void clear() => items.clear();
}

class CustomerHome extends StatefulWidget {
  final void Function(bool) onTheme;
  const CustomerHome({super.key, required this.onTheme});
  @override
  State<CustomerHome> createState() => _CustomerHomeState();
}

class _CustomerHomeState extends State<CustomerHome> {
  int tab = 0;
  bool dark = false;

  @override
  Widget build(BuildContext context) {
    final pages = [
      const ShopTab(), const CartTab(), const OrdersTab(),
    ];
    return Scaffold(
      appBar: AppBar(
        title: Row(children: [const QLogo(size: 34), const SizedBox(width: 8), Text("أهلاً ${Api.fullName ?? ''}")]),
        actions: [
          IconButton(icon: Icon(dark ? Icons.light_mode : Icons.dark_mode),
            onPressed: () { setState(() => dark = !dark); widget.onTheme(dark); }),
          IconButton(icon: const Icon(Icons.logout), onPressed: () async {
            await Api.logout(); Cart.clear();
            if (context.mounted) Navigator.of(context).pushReplacement(MaterialPageRoute(
              builder: (_) => LoginPage(onTheme: widget.onTheme)));
          }),
        ],
      ),
      body: pages[tab],
      bottomNavigationBar: NavigationBar(
        selectedIndex: tab,
        onDestinationSelected: (i) => setState(() => tab = i),
        destinations: [
          const NavigationDestination(icon: Icon(Icons.storefront), label: "المتجر"),
          NavigationDestination(
            icon: Badge(label: Text("${Cart.count}"), isLabelVisible: Cart.count > 0, child: const Icon(Icons.shopping_cart)),
            label: "السلة"),
          const NavigationDestination(icon: Icon(Icons.receipt_long), label: "طلباتي"),
        ],
      ),
    );
  }
}

class ShopTab extends StatefulWidget {
  const ShopTab({super.key});
  @override
  State<ShopTab> createState() => _ShopTabState();
}

class _ShopTabState extends State<ShopTab> {
  List<dynamic> products = [];
  List<dynamic> offers = [];
  List<dynamic> notifications = [];
  String q = "";
  bool loading = true;

  @override
  void initState() { super.initState(); load(); }

  Future<void> load() async {
    try {
      final p = await Api.call("/api/products/public", auth: false);
      final o = await Api.call("/api/offers", auth: false).catchError((_) => []);
      List<dynamic> n = [];
      if (Api.token != null) {
        n = await Api.call("/api/notifications").catchError((_) => []);
      }
      if (mounted) setState(() { products = p ?? []; offers = o ?? []; notifications = n; loading = false; });
    } catch (e) {
      if (mounted) { setState(() => loading = false); showErr(context, e); }
    }
  }

  @override
  Widget build(BuildContext context) {
    final filtered = q.isEmpty ? products
        : products.where((p) => "${p["name"]}${p["barcode"]}".contains(q)).toList();
    final unread = notifications.where((n) => n["isRead"] == false).toList();
    return RefreshIndicator(
      onRefresh: load,
      child: ListView(padding: const EdgeInsets.all(12), children: [
        if (unread.isNotEmpty)
          Card(color: kGoldLight, child: Padding(
            padding: const EdgeInsets.all(12),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text("🔔 تنبيهات", style: TextStyle(fontWeight: FontWeight.w900)),
              ...unread.take(3).map((n) => Text("• ${n["body"]}")),
            ]),
          )),
        TextField(
          decoration: const InputDecoration(prefixIcon: Icon(Icons.search), hintText: "ابحث عن منتج…"),
          onChanged: (v) => setState(() => q = v)),
        const SizedBox(height: 12),
        if (offers.isNotEmpty) ...[
          const Text("العروض الحالية", style: TextStyle(fontSize: 18, fontWeight: FontWeight.w900, color: kGold)),
          const SizedBox(height: 8),
          ...offers.map((o) => Card(child: ListTile(
            leading: const Icon(Icons.local_offer, color: kGold),
            title: Text(o["productName"], style: const TextStyle(fontWeight: FontWeight.bold)),
            subtitle: Text("${fmtPrice(o["oldPrice"])} ← ${fmtPrice(o["newPrice"])}"),
          ))),
          const SizedBox(height: 12),
        ],
        const Text("المنتجات", style: TextStyle(fontSize: 18, fontWeight: FontWeight.w900)),
        const SizedBox(height: 8),
        if (loading) const Center(child: CircularProgressIndicator()),
        GridView.count(
          crossAxisCount: 2, shrinkWrap: true, physics: const NeverScrollableScrollPhysics(),
          childAspectRatio: .72, mainAxisSpacing: 8, crossAxisSpacing: 8,
          children: filtered.map((p) => Card(child: Padding(
            padding: const EdgeInsets.all(10),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Expanded(child: Center(child: p["imageUrl"] != null
                ? Image.network("${Api.baseUrl}${p["imageUrl"]}", fit: BoxFit.cover)
                : const Icon(Icons.shopping_basket, size: 48, color: kGreenLight))),
              Text(p["name"], style: const TextStyle(fontWeight: FontWeight.bold), maxLines: 1, overflow: TextOverflow.ellipsis),
              if (p["categoryName"] != null) Text(p["categoryName"], style: const TextStyle(fontSize: 11, color: Colors.grey)),
              p["offerPrice"] != null
                ? Row(children: [
                    Text(fmtPrice(p["salePrice"]), style: const TextStyle(decoration: TextDecoration.lineThrough, fontSize: 12, color: Colors.grey)),
                    const SizedBox(width: 6),
                    Text(fmtPrice(p["offerPrice"]), style: const TextStyle(fontWeight: FontWeight.w900, color: kGold)),
                  ])
                : Text(fmtPrice(p["salePrice"]), style: const TextStyle(fontWeight: FontWeight.w900)),
              const SizedBox(height: 6),
              SizedBox(width: double.infinity, child: ElevatedButton(
                style: ElevatedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 6), textStyle: const TextStyle(fontSize: 13, fontFamily: "Cairo", fontWeight: FontWeight.bold)),
                onPressed: p["inStock"] == true ? () { Cart.add(p); showOk(context, "أُضيف للسلة ✓"); } : null,
                child: Text(p["inStock"] == true ? "أضف للسلة" : "نفدت الكمية"),
              )),
            ]),
          ))).toList(),
        ),
      ]),
    );
  }
}

class CartTab extends StatefulWidget {
  const CartTab({super.key});
  @override
  State<CartTab> createState() => _CartTabState();
}

class _CartTabState extends State<CartTab> {
  @override
  Widget build(BuildContext context) {
    final items = Cart.items.values.toList();
    if (items.isEmpty) return const Center(child: Text("سلتك فارغة"));
    return ListView(padding: const EdgeInsets.all(12), children: [
      ...items.map((i) => Card(child: ListTile(
        title: Text(i["name"], style: const TextStyle(fontWeight: FontWeight.bold)),
        subtitle: Text(fmtPrice(i["price"])),
        trailing: Row(mainAxisSize: MainAxisSize.min, children: [
          IconButton(icon: const Icon(Icons.remove_circle_outline), onPressed: () => setState(() => Cart.setQty(i["id"], (i["qty"] as num).toInt() - 1))),
          Text("${i["qty"]}", style: const TextStyle(fontWeight: FontWeight.w900)),
          IconButton(icon: const Icon(Icons.add_circle_outline), onPressed: () => setState(() => Cart.setQty(i["id"], (i["qty"] as num).toInt() + 1))),
        ]),
      ))),
      Card(color: kGreen, child: ListTile(
        title: const Text("الإجمالي (بدون التوصيل)", style: TextStyle(color: Colors.white)),
        trailing: Text(fmtPrice(Cart.total), style: const TextStyle(color: kGold, fontWeight: FontWeight.w900, fontSize: 18)),
      )),
      const SizedBox(height: 8),
      ElevatedButton(
        onPressed: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => const CheckoutPage()))
          .then((_) => setState(() {})),
        child: const Text("إتمام الطلب")),
    ]);
  }
}

class CheckoutPage extends StatefulWidget {
  const CheckoutPage({super.key});
  @override
  State<CheckoutPage> createState() => _CheckoutPageState();
}

class _CheckoutPageState extends State<CheckoutPage> {
  final address = TextEditingController();
  final notes = TextEditingController();
  String fulfillment = "Delivery";
  String paymentMethod = "CashOnDelivery"; // Prepaid / CashOnDelivery
  String codChannel = "Cash";              // Cash / Transfer (عند الاستلام)
  List<dynamic> accounts = [];
  int? accountId;
  LatLng? pin;                             // لا يُعتمد موقع بدون تحديد العميل بنفسه
  final mapController = MapController();
  bool busy = false;

  bool get needsAccount => paymentMethod == "Prepaid" || (paymentMethod == "CashOnDelivery" && codChannel == "Transfer");
  Map<String, dynamic>? get selectedAccount =>
      accounts.cast<Map<String, dynamic>?>().firstWhere((a) => a?["id"] == accountId, orElse: () => null);

  @override
  void initState() {
    super.initState();
    // حسابات التحصيل الفعالة (محافظ/حسابات المتجر) — عامة للعرض عند الدفع
    Api.call("/api/payments/collection-accounts", auth: false)
      .then((list) { if (mounted && list is List) setState(() => accounts = list); })
      .catchError((_) {});
  }

  Future<void> locateMe() async {
    try {
      var perm = await Geolocator.checkPermission();
      if (perm == LocationPermission.denied) perm = await Geolocator.requestPermission();
      if (perm == LocationPermission.denied || perm == LocationPermission.deniedForever) return;
      final pos = await Geolocator.getCurrentPosition(desiredAccuracy: LocationAccuracy.high);
      final p = LatLng(pos.latitude, pos.longitude);
      setState(() => pin = p);
      mapController.move(p, 17);
    } catch (_) { /* يحدد العميل باللمس يدويا */ }
  }

  Future<void> submit() async {
    if (fulfillment == "Delivery" && pin == null) {
      showErr(context, "حدد موقع المنزل على الخريطة ليصلك الطلب بدون اشكاليات");
      return;
    }
    if (needsAccount && accountId == null) {
      showErr(context, "اختر المحفظة أو الحساب البنكي للتحويل");
      return;
    }
    setState(() => busy = true);
    try {
      final body = <String, dynamic>{
        "orderGuid": newGuid(),
        "address": address.text, "notes": notes.text,
        "fulfillmentType": fulfillment, "paymentMethod": paymentMethod,
        if (paymentMethod == "CashOnDelivery") "paymentChannel": codChannel,
        if (needsAccount) "collectionAccountId": accountId,
        if (pin != null) "latitude": pin!.latitude, if (pin != null) "longitude": pin!.longitude,
        "items": Cart.items.values.map((i) => {"productId": i["id"], "quantity": i["qty"]}).toList(),
      };
      final order = await Api.call("/api/orders", method: "POST", body: body);
      Cart.clear();
      if (mounted) await showOrderDone(order);
      if (mounted) Navigator.pop(context);
    } catch (e) { if (mounted) showErr(context, e); }
    if (mounted) setState(() => busy = false);
  }

  // نجاح الطلب: بيانات التحويل + إرفاق صورة الإشعار (إثبات للمراجعة، ليس دفعا تلقائيا)
  Future<void> showOrderDone(Map<String, dynamic> order) async {
    String receiptState = "";
    String? receiptPath;
    await showDialog(context: context, builder: (ctx) => StatefulBuilder(
      builder: (ctx, setD) => AlertDialog(
        title: const Text("استلمنا طلبك"),
        content: SingleChildScrollView(child: Column(mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text("طلب رقم ${order["id"]}", style: const TextStyle(fontWeight: FontWeight.bold)),
            const SizedBox(height: 4),
            Text("المنتجات: ${fmtPrice(order["subTotal"])}"),
            if (order["fulfillmentType"] == "Delivery") Text("التوصيل: ${fmtPrice(order["deliveryPrice"])}"),
            Text("الإجمالي: ${fmtPrice(order["total"])}", style: const TextStyle(fontWeight: FontWeight.bold)),
            if (order["paymentChannel"] == "Transfer" && selectedAccount != null) ...[
              const Divider(),
              const Text("حوّل المبلغ إلى:", style: TextStyle(fontWeight: FontWeight.bold)),
              Text("${selectedAccount!["kind"] == "Bank" ? "حساب بنكي" : "محفظة إلكترونية"}: ${selectedAccount!["name"]}"),
              Text("${selectedAccount!["accountNumber"]}", textDirection: TextDirection.ltr,
                style: const TextStyle(fontWeight: FontWeight.bold)),
              if (selectedAccount!["accountName"] != null) Text("باسم: ${selectedAccount!["accountName"]}"),
              const SizedBox(height: 8),
              const Text("ثم أرفق صورة الإشعار (إثبات للمراجعة فقط، ويصبح الطلب مدفوعا بعد تأكيد الاستلام من موظفينا):",
                style: TextStyle(fontSize: 12)),
              const SizedBox(height: 8),
              if (receiptState != "sent")
                OutlinedButton.icon(
                  icon: const Icon(Icons.image),
                  label: Text(receiptPath == null ? "اختيار صورة الإشعار" : "تم اختيار الصورة ✓"),
                  onPressed: () async {
                    final x = await ImagePicker().pickImage(source: ImageSource.gallery, maxWidth: 1600);
                    if (x != null) setD(() => receiptPath = x.path);
                  }),
              if (receiptPath != null && receiptState != "sent")
                ElevatedButton(
                  onPressed: receiptState == "uploading" ? null : () async {
                    setD(() => receiptState = "uploading");
                    try {
                      await Api.upload("/api/orders/${order["id"]}/receipt", receiptPath!);
                      setD(() => receiptState = "sent");
                    } catch (e) { setD(() => receiptState = "$e"); }
                  },
                  child: Text(receiptState == "uploading" ? "جاري الرفع…" : "إرسال صورة الإشعار")),
              if (receiptState == "sent")
                const Text("استلمنا الإشعار وسنراجعه ونؤكد الدفع ✓", style: TextStyle(color: Colors.green)),
              if (receiptState.isNotEmpty && receiptState != "sent" && receiptState != "uploading")
                Text(receiptState, style: const TextStyle(color: Colors.red, fontSize: 12)),
            ] else
              const Padding(padding: EdgeInsets.only(top: 8),
                child: Text("الدفع كاش للمندوب عند الاستلام. سنتواصل معك على جوالك.", style: TextStyle(fontSize: 12))),
          ])),
        actions: [TextButton(onPressed: () => Navigator.pop(ctx), child: const Text("حسناً"))],
      )));
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text("إتمام الطلب")),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        const Text("طريقة الاستلام", style: TextStyle(fontWeight: FontWeight.bold)),
        const SizedBox(height: 8),
        SegmentedButton<String>(
          segments: const [
            ButtonSegment(value: "Delivery", label: Text("توصيل للبيت"), icon: Icon(Icons.delivery_dining)),
            ButtonSegment(value: "Pickup", label: Text("استلام من المحل"), icon: Icon(Icons.store)),
          ],
          selected: {fulfillment},
          onSelectionChanged: (s) => setState(() => fulfillment = s.first),
        ),
        const SizedBox(height: 12),
        if (fulfillment == "Delivery") ...[
          TextField(controller: address, decoration: const InputDecoration(labelText: "العنوان")),
          const SizedBox(height: 12),
          Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
            const Expanded(child: Text("موقع المنزل على الخريطة (إجباري)", style: TextStyle(fontWeight: FontWeight.bold))),
            TextButton.icon(onPressed: locateMe, icon: const Icon(Icons.my_location, size: 16), label: const Text("موقعي الحالي")),
          ]),
          SizedBox(height: 220, child: ClipRRect(borderRadius: BorderRadius.circular(12), child: FlutterMap(
            mapController: mapController,
            options: MapOptions(
              initialCenter: pin ?? const LatLng(13.5795, 44.0209), // عرض مبدئي: تعز — ليس موقعا معتمدا
              initialZoom: 14,
              onTap: (_, latlng) => setState(() => pin = latlng),
            ),
            children: [
              TileLayer(urlTemplate: "https://tile.openstreetmap.org/{z}/{x}/{y}.png"),
              if (pin != null) MarkerLayer(markers: [
                Marker(point: pin!, width: 40, height: 40,
                  child: const Icon(Icons.location_pin, color: Colors.red, size: 40)),
              ]),
            ],
          ))),
          Text(pin == null ? "المس الخريطة أو استخدم زر موقعي الحالي — لن يُعتمد أي موقع بدون تحديدك"
              : "تم تحديد الموقع — المس مكانا آخر للتعديل",
            style: const TextStyle(fontSize: 12)),
        ],
        const SizedBox(height: 12),
        TextField(controller: notes, decoration: const InputDecoration(labelText: "ملاحظات (اختياري)")),
        const SizedBox(height: 12),
        const Text("طريقة الدفع", style: TextStyle(fontWeight: FontWeight.bold)),
        const SizedBox(height: 8),
        SegmentedButton<String>(
          segments: const [
            ButtonSegment(value: "CashOnDelivery", label: Text("عند الاستلام")),
            ButtonSegment(value: "Prepaid", label: Text("مقدما")),
          ],
          selected: {paymentMethod},
          onSelectionChanged: (s) => setState(() => paymentMethod = s.first),
        ),
        if (paymentMethod == "CashOnDelivery") ...[
          const SizedBox(height: 8),
          SegmentedButton<String>(
            segments: const [
              ButtonSegment(value: "Cash", label: Text("كاش للمندوب")),
              ButtonSegment(value: "Transfer", label: Text("تحويل")),
            ],
            selected: {codChannel},
            onSelectionChanged: (s) => setState(() => codChannel = s.first),
          ),
        ],
        if (needsAccount) ...[
          const SizedBox(height: 8),
          if (accounts.isEmpty)
            const Text("لا توجد محافظ أو حسابات متاحة حاليا.", style: TextStyle(fontSize: 12))
          else
            ...accounts.map((a) => Card(
              color: accountId == a["id"] ? const Color(0x33C9A227) : null,
              child: ListTile(
                onTap: () => setState(() => accountId = a["id"]),
                title: Text(a["name"] ?? "", style: const TextStyle(fontWeight: FontWeight.bold)),
                subtitle: Text("${a["kind"] == "Bank" ? "حساب بنكي" : "محفظة إلكترونية"} — ${a["accountNumber"]}${a["accountName"] != null ? " — ${a["accountName"]}" : ""}"),
                trailing: accountId == a["id"] ? const Icon(Icons.check_circle, color: kGold) : null,
              ))),
          const Text("بعد تأكيد الطلب أرفق صورة إشعار التحويل لنراجعها ونؤكد الدفع.", style: TextStyle(fontSize: 12)),
        ],
        const SizedBox(height: 20),
        ElevatedButton(onPressed: busy ? null : submit,
          child: Text(busy ? "جاري إرسال الطلب…" : "تأكيد الطلب — ${fmtPrice(Cart.total)}")),
      ]),
    );
  }
}

class OrdersTab extends StatefulWidget {
  const OrdersTab({super.key});
  @override
  State<OrdersTab> createState() => _OrdersTabState();
}

class _OrdersTabState extends State<OrdersTab> {
  List<dynamic> orders = [];
  Map<String, dynamic>? statement;
  bool loading = true;

  @override
  void initState() { super.initState(); load(); }

  Future<void> load() async {
    try {
      final o = await Api.call("/api/customers/me/orders");
      final st = await Api.call("/api/customers/me/statement").catchError((_) => null);
      if (mounted) setState(() { orders = o ?? []; statement = st; loading = false; });
    } catch (e) { if (mounted) { setState(() => loading = false); showErr(context, e); } }
  }

  Future<void> reorder(int id) async {
    try { await Api.call("/api/orders/$id/reorder", method: "POST"); showOk(context, "أُنشئ طلب جديد بنفس الأصناف ✓"); load(); }
    catch (e) { if (mounted) showErr(context, e); }
  }

  Future<void> rate(Map<String, dynamic> order) async {
    int orderStars = 5, courierStars = 5;
    final comment = TextEditingController();
    final ok = await showDialog<bool>(context: context, builder: (ctx) => StatefulBuilder(
      builder: (ctx, setD) => AlertDialog(
        title: Text("تقييم الطلب #${order["id"]}"),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          const Text("الطلب"),
          Row(mainAxisAlignment: MainAxisAlignment.center, children: List.generate(5, (i) =>
            IconButton(icon: Icon(Icons.star, color: i < orderStars ? kGold : Colors.grey),
              onPressed: () => setD(() => orderStars = i + 1)))),
          const Text("المندوب"),
          Row(mainAxisAlignment: MainAxisAlignment.center, children: List.generate(5, (i) =>
            IconButton(icon: Icon(Icons.star, color: i < courierStars ? kGold : Colors.grey),
              onPressed: () => setD(() => courierStars = i + 1)))),
          TextField(controller: comment, decoration: const InputDecoration(labelText: "تعليق (اختياري)")),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text("إلغاء")),
          ElevatedButton(onPressed: () => Navigator.pop(ctx, true), child: const Text("إرسال")),
        ],
      )));
    if (ok != true) return;
    try {
      await Api.call("/api/orders/${order["id"]}/rate", method: "POST",
        body: {"orderStars": orderStars, "courierStars": courierStars, "comment": comment.text});
      if (mounted) showOk(context, "شكراً لتقييمك ✓");
    } catch (e) { if (mounted) showErr(context, e); }
  }

  @override
  Widget build(BuildContext context) {
    if (loading) return const Center(child: CircularProgressIndicator());
    return RefreshIndicator(onRefresh: load, child: ListView(padding: const EdgeInsets.all(12), children: [
      if (statement != null)
        Card(child: Padding(padding: const EdgeInsets.all(14), child: Row(
          mainAxisAlignment: MainAxisAlignment.spaceAround, children: [
            _stat("الحركات", statement!["totalDebit"]),
            _stat("المدفوع", statement!["totalCredit"]),
            _stat("المتبقي", statement!["balance"], gold: true),
          ]))),
      if (orders.isEmpty) const Padding(padding: EdgeInsets.all(30), child: Center(child: Text("لا توجد طلبات بعد"))),
      ...orders.map((o) => Card(child: Padding(padding: const EdgeInsets.all(12), child: Column(
        crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
            Text("طلب #${o["id"]}", style: const TextStyle(fontWeight: FontWeight.w900)),
            Chip(label: Text(orderStatuses[o["status"]] ?? o["status"], style: const TextStyle(fontSize: 12))),
          ]),
          Text(fmtDate(o["orderDate"]), style: const TextStyle(fontSize: 12, color: Colors.grey)),
          const SizedBox(height: 6),
          Text((o["details"] as List).map((d) => "${d["productName"]} × ${d["quantity"]}").join("، ")),
          const SizedBox(height: 6),
          Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
            Text(fmtPrice(o["total"]), style: const TextStyle(fontWeight: FontWeight.w900, color: kGold)),
            Row(children: [
              TextButton(onPressed: () => reorder(o["id"]), child: const Text("اطلب مرة ثانية")),
              if (o["status"] == "Delivered")
                TextButton(onPressed: () => rate(o), child: const Text("قيّم", style: TextStyle(color: kGold))),
            ]),
          ]),
        ])))),
    ]));
  }

  Widget _stat(String label, dynamic v, {bool gold = false}) => Column(children: [
    Text(label, style: const TextStyle(fontSize: 12, color: Colors.grey)),
    Text(fmtPrice(v), style: TextStyle(fontWeight: FontWeight.w900, fontSize: 16, color: gold ? kGold : null)),
  ]);
}

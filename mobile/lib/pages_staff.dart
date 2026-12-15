import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';
import 'api.dart';
import 'theme.dart';
import 'pages_login.dart';

String d10(dynamic v) { final s = "$v"; return s.length >= 10 ? s.substring(0, 10) : s; }

/// بوابة الكاشير والمدير: الطلبات + المنتجات + العروض + التنبيهات
class StaffHome extends StatefulWidget {
  final void Function(bool) onTheme;
  final bool isAdmin;
  const StaffHome({super.key, required this.onTheme, required this.isAdmin});
  @override
  State<StaffHome> createState() => _StaffHomeState();
}

class _StaffHomeState extends State<StaffHome> {
  int tab = 0;
  bool dark = false;
  @override
  Widget build(BuildContext context) {
    final pages = widget.isAdmin
        ? [const OrdersTabStaff(), const ProductsTab(), const OffersTab(), const AlertsTab()]
        : [const OrdersTabStaff(), const AlertsTab()];
    final dests = widget.isAdmin
        ? const [
            NavigationDestination(icon: Icon(Icons.receipt_long), label: "الطلبات"),
            NavigationDestination(icon: Icon(Icons.inventory_2), label: "المنتجات"),
            NavigationDestination(icon: Icon(Icons.local_offer), label: "العروض"),
            NavigationDestination(icon: Icon(Icons.notifications_active), label: "التنبيهات"),
          ]
        : const [
            NavigationDestination(icon: Icon(Icons.receipt_long), label: "الطلبات"),
            NavigationDestination(icon: Icon(Icons.notifications_active), label: "التنبيهات"),
          ];
    return Scaffold(
      appBar: AppBar(
        title: Text(widget.isAdmin ? "لوحة المدير" : "شاشة الكاشير"),
        actions: [
          IconButton(icon: Icon(dark ? Icons.light_mode : Icons.dark_mode),
            onPressed: () { setState(() => dark = !dark); widget.onTheme(dark); }),
          IconButton(icon: const Icon(Icons.logout), onPressed: () async {
            await Api.logout();
            if (context.mounted) Navigator.of(context).pushReplacement(MaterialPageRoute(
              builder: (_) => LoginPage(onTheme: widget.onTheme)));
          }),
        ],
      ),
      body: pages[tab],
      bottomNavigationBar: NavigationBar(
        selectedIndex: tab, onDestinationSelected: (i) => setState(() => tab = i),
        destinations: dests),
    );
  }
}

class OrdersTabStaff extends StatefulWidget {
  const OrdersTabStaff({super.key});
  @override
  State<OrdersTabStaff> createState() => _OrdersTabStaffState();
}

class _OrdersTabStaffState extends State<OrdersTabStaff> {
  List<dynamic> orders = [];
  String filter = "";
  bool loading = true;

  @override
  void initState() { super.initState(); load(); }
  Future<void> load() async {
    try {
      final o = await Api.call("/api/orders${filter.isEmpty ? "" : "?status=$filter"}");
      if (mounted) setState(() { orders = o ?? []; loading = false; });
    } catch (e) { if (mounted) { setState(() => loading = false); showErr(context, e); } }
  }
  Future<void> setStatus(int id, String status) async {
    try { await Api.call("/api/orders/$id/status", method: "PUT", body: {"status": status}); load(); }
    catch (e) { if (mounted) showErr(context, e); }
  }

  // عرض صورة الإشعار (محمية بالتوكن) داخل التطبيق
  Future<void> showReceipt(Map<String, dynamic> o) async {
    try {
      final bytes = await Api.download("/api/orders/${o["id"]}/receipt/image");
      if (!mounted) return;
      await showDialog(context: context, builder: (ctx) => Dialog(child: Padding(
        padding: const EdgeInsets.all(12), child: Column(mainAxisSize: MainAxisSize.min, children: [
          Text("إشعار الطلب #${o["id"]} — ${o["customerName"]} — ${fmtPrice(o["total"])}",
            style: const TextStyle(fontWeight: FontWeight.bold)),
          const SizedBox(height: 8),
          Flexible(child: InteractiveViewer(child: Image.memory(bytes))),
          TextButton(onPressed: () => Navigator.of(ctx).pop(), child: const Text("إغلاق")),
        ]))));
    } catch (e) { if (mounted) showErr(context, e); }
  }

  // تأكيد استلام التحويل بعد مراجعة الإشعار (يتطلب صلاحية payments.verify)
  Future<void> confirmPayment(Map<String, dynamic> o) async {
    final ok = await showDialog<bool>(context: context, builder: (ctx) => AlertDialog(
      title: const Text("تأكيد استلام المبلغ"),
      content: Text("تأكيد استلام ${fmtPrice(o["total"])} للطلب #${o["id"]} من ${o["customerName"]}؟\n\nتأكد فعلياً من وصول المبلغ إلى الحساب قبل التأكيد."),
      actions: [
        TextButton(onPressed: () => Navigator.of(ctx).pop(false), child: const Text("إلغاء")),
        ElevatedButton(onPressed: () => Navigator.of(ctx).pop(true), child: const Text("تأكيد الاستلام")),
      ]));
    if (ok != true) return;
    try {
      await Api.call("/api/orders/${o["id"]}/payment-status", method: "PUT", body: {"paymentStatus": "Verified"});
      if (mounted) showOk(context, "سُجّل الدفع ✓");
      load();
    } catch (e) { if (mounted) showErr(context, e); }
  }

  Future<void> rejectPayment(Map<String, dynamic> o) async {
    final note = TextEditingController();
    final ok = await showDialog<bool>(context: context, builder: (ctx) => AlertDialog(
      title: const Text("رفض الإشعار"),
      content: TextField(controller: note, decoration: const InputDecoration(labelText: "سبب الرفض (يظهر للزبون)")),
      actions: [
        TextButton(onPressed: () => Navigator.of(ctx).pop(false), child: const Text("إلغاء")),
        ElevatedButton(onPressed: () => Navigator.of(ctx).pop(true), child: const Text("رفض")),
      ]));
    if (ok != true || note.text.trim().isEmpty) return;
    try {
      await Api.call("/api/orders/${o["id"]}/payment-status", method: "PUT",
        body: {"paymentStatus": "Rejected", "note": note.text.trim()});
      load();
    } catch (e) { if (mounted) showErr(context, e); }
  }

  @override
  Widget build(BuildContext context) {
    return Column(children: [
      Padding(padding: const EdgeInsets.all(8), child: DropdownButtonFormField<String>(
        value: filter.isEmpty ? null : filter,
        decoration: const InputDecoration(labelText: "تصفية بالحالة"),
        items: orderStatuses.entries.map((e) => DropdownMenuItem(value: e.key, child: Text(e.value))).toList(),
        onChanged: (v) { filter = v ?? ""; load(); },
      )),
      Expanded(child: loading ? const Center(child: CircularProgressIndicator())
        : RefreshIndicator(onRefresh: load, child: ListView(padding: const EdgeInsets.all(8), children: [
          if (orders.isEmpty) const Padding(padding: EdgeInsets.all(30), child: Center(child: Text("لا توجد طلبات"))),
          ...orders.map((o) => Card(child: Padding(padding: const EdgeInsets.all(12), child: Column(
            crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                Text("#${o["id"]} — ${o["customerName"]}", style: const TextStyle(fontWeight: FontWeight.w900)),
                Text(fmtDate(o["orderDate"]), style: const TextStyle(fontSize: 11, color: Colors.grey)),
              ]),
              Text((o["details"] as List).map((d) => "${d["productName"]} × ${d["quantity"]}").join("، ")),
              if (o["address"] != null) Text("📍 ${o["address"]}", style: const TextStyle(fontSize: 12)),
              Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                Text(fmtPrice(o["total"]), style: const TextStyle(fontWeight: FontWeight.w900, color: kGold)),
                DropdownButton<String>(
                  value: o["status"],
                  underline: const SizedBox(),
                  items: orderStatuses.entries.map((e) => DropdownMenuItem(value: e.key, child: Text(e.value))).toList(),
                  onChanged: (v) { if (v != null) setStatus(o["id"], v); }),
              ]),
              // مراجعة إشعار التحويل — لمن يملك صلاحية تأكيد الدفع فقط
              if (o["paymentStatus"] == "PendingVerification" && Api.has("payments.verify"))
                Padding(padding: const EdgeInsets.only(top: 6), child: Wrap(spacing: 8, runSpacing: 4, children: [
                  if (o["receiptImagePath"] != null)
                    OutlinedButton.icon(icon: const Icon(Icons.receipt_long, size: 18),
                      label: const Text("عرض الإشعار"), onPressed: () => showReceipt(o)),
                  ElevatedButton.icon(icon: const Icon(Icons.check_circle, size: 18),
                    label: const Text("تأكيد الاستلام"), onPressed: () => confirmPayment(o)),
                  OutlinedButton.icon(icon: const Icon(Icons.cancel, size: 18, color: Colors.red),
                    label: const Text("رفض", style: TextStyle(color: Colors.red)),
                    onPressed: () => rejectPayment(o)),
                ])),
              if (o["paymentStatus"] == "Verified")
                const Padding(padding: EdgeInsets.only(top: 4),
                  child: Text("مدفوع ✓", style: TextStyle(color: Colors.green, fontWeight: FontWeight.bold, fontSize: 12))),
              if (o["paymentStatus"] == "Rejected")
                const Padding(padding: EdgeInsets.only(top: 4),
                  child: Text("إشعار مرفوض ✗", style: TextStyle(color: Colors.red, fontWeight: FontWeight.bold, fontSize: 12))),
            ])))),
        ]))),
    ]);
  }
}

class ProductsTab extends StatefulWidget {
  const ProductsTab({super.key});
  @override
  State<ProductsTab> createState() => _ProductsTabState();
}

class _ProductsTabState extends State<ProductsTab> {
  List<dynamic> products = [];
  bool loading = true;

  @override
  void initState() { super.initState(); load(); }
  Future<void> load() async {
    try {
      final p = await Api.call("/api/products");
      if (mounted) setState(() { products = p ?? []; loading = false; });
    } catch (e) { if (mounted) { setState(() => loading = false); showErr(context, e); } }
  }

  Future<void> edit([Map<String, dynamic>? p]) async {
    final name = TextEditingController(text: p?["name"] ?? "");
    final barcode = TextEditingController(text: p?["barcode"] ?? "");
    final purchase = TextEditingController(text: "${p?["purchasePrice"] ?? ""}");
    final sale = TextEditingController(text: "${p?["salePrice"] ?? ""}");
    final qty = TextEditingController(text: "${p?["quantity"] ?? ""}");
    bool active = p?["isActive"] ?? true;
    final ok = await showDialog<bool>(context: context, builder: (ctx) => StatefulBuilder(
      builder: (ctx, setD) => AlertDialog(
        title: Text(p == null ? "منتج جديد" : "تعديل: ${p["name"]}"),
        content: SingleChildScrollView(child: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(controller: name, decoration: const InputDecoration(labelText: "الاسم")),
          TextField(controller: barcode, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: "الباركود")),
          TextField(controller: purchase, keyboardType: TextInputType.number, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: "سعر الشراء")),
          TextField(controller: sale, keyboardType: TextInputType.number, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: "سعر البيع")),
          TextField(controller: qty, keyboardType: TextInputType.number, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: "الكمية")),
          SwitchListTile(value: active, onChanged: (v) => setD(() => active = v), title: const Text("فعّال")),
        ])),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text("إلغاء")),
          ElevatedButton(onPressed: () => Navigator.pop(ctx, true), child: const Text("حفظ")),
        ],
      )));
    if (ok != true) return;
    try {
      final body = {
        "name": name.text, "barcode": barcode.text,
        "purchasePrice": num.parse(purchase.text), "salePrice": num.parse(sale.text),
        "quantity": num.parse(qty.text), "isActive": active,
      };
      if (p == null) { await Api.call("/api/products", method: "POST", body: body); }
      else { await Api.call("/api/products/${p["id"]}", method: "PUT", body: body); }
      load();
    } catch (e) { if (mounted) showErr(context, e); }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      floatingActionButton: FloatingActionButton(onPressed: () => edit(), backgroundColor: kGold, child: const Icon(Icons.add)),
      body: loading ? const Center(child: CircularProgressIndicator())
        : RefreshIndicator(onRefresh: load, child: ListView.builder(
          padding: const EdgeInsets.all(8), itemCount: products.length,
          itemBuilder: (_, i) {
            final p = products[i];
            return Card(child: ListTile(
              title: Text(p["name"], style: const TextStyle(fontWeight: FontWeight.bold)),
              subtitle: Text("بيع ${fmtPrice(p["salePrice"])} · شراء ${fmtPrice(p["purchasePrice"])} · كمية ${p["quantity"]}"),
              trailing: IconButton(icon: const Icon(Icons.edit, color: kGreen), onPressed: () => edit(p)),
            ));
          })),
    );
  }
}

class OffersTab extends StatefulWidget {
  const OffersTab({super.key});
  @override
  State<OffersTab> createState() => _OffersTabState();
}

class _OffersTabState extends State<OffersTab> {
  List<dynamic> offers = [];
  List<dynamic> products = [];
  bool loading = true;

  @override
  void initState() { super.initState(); load(); }
  Future<void> load() async {
    try {
      final o = await Api.call("/api/offers?all=true");
      final p = await Api.call("/api/products");
      if (mounted) setState(() { offers = o ?? []; products = p ?? []; loading = false; });
    } catch (e) { if (mounted) { setState(() => loading = false); showErr(context, e); } }
  }

  Future<void> add() async {
    int? productId;
    final newPrice = TextEditingController();
    DateTime start = DateTime.now(), end = DateTime.now().add(const Duration(days: 7));
    final ok = await showDialog<bool>(context: context, builder: (ctx) => StatefulBuilder(
      builder: (ctx, setD) {
        final prod = products.firstWhere((x) => x["id"] == productId, orElse: () => null);
        return AlertDialog(
          title: const Text("عرض جديد"),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            DropdownButtonFormField<int>(
              decoration: const InputDecoration(labelText: "المنتج"),
              items: products.map<DropdownMenuItem<int>>((x) =>
                DropdownMenuItem(value: x["id"] as int, child: Text("${x["name"]} — ${fmtPrice(x["salePrice"])}"))).toList(),
              onChanged: (v) => setD(() => productId = v)),
            if (prod != null) Text("السعر الحالي: ${fmtPrice(prod["salePrice"])}"),
            TextField(controller: newPrice, keyboardType: TextInputType.number, textDirection: TextDirection.ltr,
              decoration: const InputDecoration(labelText: "سعر العرض")),
            const SizedBox(height: 8),
            Text("من ${d10(start)} إلى ${d10(end)}"),
            TextButton(onPressed: () async {
              final d = await showDatePicker(context: ctx, firstDate: DateTime(2024), lastDate: DateTime(2030), initialDate: end);
              if (d != null) setD(() => end = d);
            }, child: const Text("تغيير تاريخ النهاية")),
          ]),
          actions: [
            TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text("إلغاء")),
            ElevatedButton(onPressed: () => Navigator.pop(ctx, true), child: const Text("إنشاء + إشعار الزبائن")),
          ],
        );
      }));
    if (ok != true || productId == null) return;
    try {
      final prod = products.firstWhere((x) => x["id"] == productId);
      await Api.call("/api/offers", method: "POST", body: {
        "productId": productId, "oldPrice": prod["salePrice"], "newPrice": num.parse(newPrice.text),
        "startDate": start.toIso8601String(), "endDate": end.toIso8601String(), "isActive": true,
      });
      if (mounted) showOk(context, "أُنشئ العرض وأُرسل إشعار تلقائي للزبائن ✓");
      load();
    } catch (e) { if (mounted) showErr(context, e); }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      floatingActionButton: FloatingActionButton(onPressed: add, backgroundColor: kGold, child: const Icon(Icons.add)),
      body: loading ? const Center(child: CircularProgressIndicator())
        : RefreshIndicator(onRefresh: load, child: ListView(padding: const EdgeInsets.all(8), children: [
          if (offers.isEmpty) const Padding(padding: EdgeInsets.all(30), child: Center(child: Text("لا توجد عروض"))),
          ...offers.map((o) => Card(child: ListTile(
            leading: Icon(Icons.local_offer, color: o["isActive"] == true ? kGold : Colors.grey),
            title: Text(o["productName"], style: const TextStyle(fontWeight: FontWeight.bold)),
            subtitle: Text("${fmtPrice(o["oldPrice"])} ← ${fmtPrice(o["newPrice"])} · ${o["isActive"] == true ? "فعّال" : "منتهي"}"),
            trailing: IconButton(icon: const Icon(Icons.delete, color: Colors.red), onPressed: () async {
              try { await Api.call("/api/offers/${o["id"]}", method: "DELETE"); load(); }
              catch (e) { if (mounted) showErr(context, e); }
            }),
          ))),
        ])),
    );
  }
}

class AlertsTab extends StatefulWidget {
  const AlertsTab({super.key});
  @override
  State<AlertsTab> createState() => _AlertsTabState();
}

class _AlertsTabState extends State<AlertsTab> {
  Map<String, List<dynamic>> data = {};
  bool loading = true;

  @override
  void initState() { super.initState(); load(); }
  Future<void> load() async {
    try {
      final low = await Api.call("/api/inventory/low-stock");
      final exp = await Api.call("/api/inventory/expiring-soon");
      final stag = await Api.call("/api/inventory/stagnant");
      if (mounted) setState(() { data = {"low": low ?? [], "exp": exp ?? [], "stag": stag ?? []}; loading = false; });
    } catch (e) { if (mounted) { setState(() => loading = false); showErr(context, e); } }
  }

  Color levelColor(String? l) => l == "عاجل" ? Colors.red : l == "قريب" ? Colors.orange : Colors.amber;

  /// اقتراح عرض على منتج راكد: خصم 10% لمدة أسبوع + إشعار تلقائي لكل الزبائن من الـ API
  Future<void> suggestOffer(Map<String, dynamic> p) async {
    final sale = (p["salePrice"] as num).toDouble();
    final suggested = (sale * 0.9 * 100).round() / 100;
    final ok = await showDialog<bool>(context: context, builder: (ctx) => AlertDialog(
      title: Text("عرض مقترح: ${p["name"]}"),
      content: Text("السعر الحالي: ${fmtPrice(sale)}\nسعر العرض المقترح (خصم 10%): ${fmtPrice(suggested)}\nلمدة 7 أيام، وسيصل إشعار تلقائي لكل الزبائن."),
      actions: [
        TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text("إلغاء")),
        ElevatedButton(onPressed: () => Navigator.pop(ctx, true), child: const Text("إنشاء العرض")),
      ]));
    if (ok != true) return;
    try {
      await Api.call("/api/offers", method: "POST", body: {
        "productId": p["id"], "oldPrice": sale, "newPrice": suggested,
        "startDate": DateTime.now().toIso8601String(),
        "endDate": DateTime.now().add(const Duration(days: 7)).toIso8601String(),
        "isActive": true,
      });
      if (mounted) showOk(context, "أُنشئ العرض وأُرسل إشعار تلقائي لكل الزبائن ✓");
    } catch (e) { if (mounted) showErr(context, e); }
  }

  @override
  Widget build(BuildContext context) {
    if (loading) return const Center(child: CircularProgressIndicator());
    return RefreshIndicator(onRefresh: load, child: ListView(padding: const EdgeInsets.all(12), children: [
      const Text("تنبيهات تاريخ الانتهاء (30/14/7 يوم)", style: TextStyle(fontWeight: FontWeight.w900, fontSize: 16)),
      ...(data["exp"] ?? []).map((p) => Card(child: ListTile(
        leading: Icon(Icons.warning, color: levelColor(p["alertLevel"])),
        title: Text(p["name"], style: const TextStyle(fontWeight: FontWeight.bold)),
        subtitle: Text("ينتهي ${d10(p["expiryDate"])} — متبقي ${p["daysLeft"]} يوم"),
        trailing: Chip(label: Text(p["alertLevel"] ?? "", style: const TextStyle(fontSize: 11))),
      ))),
      const SizedBox(height: 16),
      const Text("أصناف شارفت على النفاد", style: TextStyle(fontWeight: FontWeight.w900, fontSize: 16)),
      ...(data["low"] ?? []).map((p) => Card(child: ListTile(
        leading: const Icon(Icons.inventory, color: Colors.orange),
        title: Text(p["name"], style: const TextStyle(fontWeight: FontWeight.bold)),
        subtitle: Text("المتبقي: ${p["quantity"]}"),
      ))),
      const SizedBox(height: 16),
      const Text("أصناف راكدة (30 يوم بدون بيع)", style: TextStyle(fontWeight: FontWeight.w900, fontSize: 16)),
      ...(data["stag"] ?? []).map((p) => Card(child: ListTile(
        leading: const Icon(Icons.pause_circle, color: Colors.grey),
        title: Text(p["name"], style: const TextStyle(fontWeight: FontWeight.bold)),
        subtitle: Text("الكمية: ${p["quantity"]} · آخر بيع: ${p["lastSoldAt"] == null ? "لم يُبع أبداً" : d10(p["lastSoldAt"])}"),
        trailing: TextButton(
          onPressed: () => suggestOffer(p),
          child: const Text("اقترح عرض", style: TextStyle(color: kGold, fontWeight: FontWeight.bold))),
      ))),
    ]));
  }
}

/// شاشة الموصل: الطلبات الجاهزة وفي الطريق + تحديث الحالة
class DeliveryHome extends StatefulWidget {
  final void Function(bool) onTheme;
  const DeliveryHome({super.key, required this.onTheme});
  @override
  State<DeliveryHome> createState() => _DeliveryHomeState();
}

class _DeliveryHomeState extends State<DeliveryHome> {
  List<dynamic> orders = [];
  bool loading = true;
  bool dark = false;

  @override
  void initState() { super.initState(); load(); }
  Future<void> load() async {
    try {
      final o = await Api.call("/api/orders");
      if (mounted) setState(() {
        orders = (o as List).where((x) => ["Ready", "OutForDelivery"].contains(x["status"])).toList();
        loading = false;
      });
    } catch (e) { if (mounted) { setState(() => loading = false); showErr(context, e); } }
  }
  Future<void> setStatus(int id, String status) async {
    try { await Api.call("/api/orders/$id/status", method: "PUT", body: {"status": status}); load(); }
    catch (e) { if (mounted) showErr(context, e); }
  }
  // المندوب يؤكد استلام الكاش من الزبون (يتطلب صلاحية تأكيد الدفع من المدير)
  Future<void> collectCash(int id) async {
    try {
      await Api.call("/api/orders/$id/payment-status", method: "PUT", body: {"paymentStatus": "CollectedByCourier"});
      if (mounted) showOk(context, "سُجّل استلام المبلغ ✓");
      load();
    } catch (e) { if (mounted) showErr(context, e); }
  }
  Future<void> callCustomer(String phone) async {
    final uri = Uri.parse("tel:$phone");
    try { await launchUrl(uri); } catch (_) { if (mounted) showErr(context, "تعذر فتح الاتصال"); }
  }
  Future<void> openMap(double lat, double lng) async {
    final uri = Uri.parse("https://www.google.com/maps/search/?api=1&query=$lat,$lng");
    try { await launchUrl(uri, mode: LaunchMode.externalApplication); }
    catch (_) { if (mounted) showErr(context, "تعذر فتح الخرائط"); }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text("طلبات التوصيل"), actions: [
        IconButton(icon: Icon(dark ? Icons.light_mode : Icons.dark_mode),
          onPressed: () { setState(() => dark = !dark); widget.onTheme(dark); }),
        IconButton(icon: const Icon(Icons.logout), onPressed: () async {
          await Api.logout();
          if (context.mounted) Navigator.of(context).pushReplacement(MaterialPageRoute(
            builder: (_) => LoginPage(onTheme: widget.onTheme)));
        }),
      ]),
      body: loading ? const Center(child: CircularProgressIndicator())
        : RefreshIndicator(onRefresh: load, child: ListView(padding: const EdgeInsets.all(8), children: [
          if (orders.isEmpty) const Padding(padding: EdgeInsets.all(30), child: Center(child: Text("لا توجد طلبات للتوصيل حالياً"))),
          ...orders.map((o) => Card(child: Padding(padding: const EdgeInsets.all(12), child: Column(
            crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                Text("#${o["id"]} — ${o["customerName"]}", style: const TextStyle(fontWeight: FontWeight.w900)),
                Chip(label: Text(orderStatuses[o["status"]] ?? o["status"], style: const TextStyle(fontSize: 12))),
              ]),
              Row(children: [
                Expanded(child: Text("هاتف الزبون: ${o["customerPhone"]}", textDirection: TextDirection.ltr)),
                IconButton(icon: const Icon(Icons.call, color: Colors.green), tooltip: "اتصال بالزبون",
                  onPressed: () => callCustomer("${o["customerPhone"]}")),
              ]),
              if (o["address"] != null) Text("العنوان: ${o["address"]}"),
              if (o["latitude"] != null && o["longitude"] != null)
                TextButton.icon(
                  icon: const Icon(Icons.location_pin, size: 18, color: Colors.red),
                  label: const Text("فتح موقع المنزل في الخرائط"),
                  onPressed: () => openMap((o["latitude"] as num).toDouble(), (o["longitude"] as num).toDouble())),
              Text((o["details"] as List).map((d) => "${d["productName"]} × ${d["quantity"]}").join("، ")),
              const SizedBox(height: 4),
              Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                Text(fmtPrice(o["total"]), style: const TextStyle(fontWeight: FontWeight.w900, color: kGold)),
                ElevatedButton(
                  onPressed: () => setStatus(o["id"], o["status"] == "Ready" ? "OutForDelivery" : "Delivered"),
                  child: Text(o["status"] == "Ready" ? "استلمت الطلب" : "تم التوصيل")),
              ]),
              // تحصيل الكاش: يظهر لطلبات الدفع عند الاستلام كاش غير المدفوعة
              if (o["status"] == "OutForDelivery" && o["paymentMethod"] == "CashOnDelivery"
                  && o["paymentChannel"] == "Cash" && o["paymentStatus"] != "Verified")
                Padding(padding: const EdgeInsets.only(top: 6), child: SizedBox(width: double.infinity,
                  child: OutlinedButton.icon(
                    icon: const Icon(Icons.payments, color: kGold),
                    label: const Text("استلمت المبلغ كاشاً من الزبون"),
                    onPressed: () => collectCash(o["id"])))),
            ])))),
        ])),
    );
  }
}

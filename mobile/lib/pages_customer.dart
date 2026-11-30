import 'package:flutter/material.dart';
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
  bool busy = false;

  Future<void> submit() async {
    setState(() => busy = true);
    try {
      final body = {
        "orderGuid": newGuid(),
        "address": address.text, "notes": notes.text,
        "fulfillmentType": fulfillment, "paymentMethod": "CashOnDelivery",
        "items": Cart.items.values.map((i) => {"productId": i["id"], "quantity": i["qty"]}).toList(),
      };
      final order = await Api.call("/api/orders", method: "POST", body: body);
      Cart.clear();
      if (mounted) {
        await showDialog(context: context, builder: (_) => AlertDialog(
          title: const Text("✅ استلمنا طلبك"),
          content: Text("طلب رقم ${order["id"]}\nالإجمالي: ${fmtPrice(order["total"])}\nالدفع عند الاستلام"),
          actions: [TextButton(onPressed: () => Navigator.pop(context), child: const Text("حسناً"))],
        ));
        if (mounted) Navigator.pop(context);
      }
    } catch (e) { if (mounted) showErr(context, e); }
    if (mounted) setState(() => busy = false);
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
        if (fulfillment == "Delivery")
          TextField(controller: address, decoration: const InputDecoration(labelText: "العنوان")),
        const SizedBox(height: 12),
        TextField(controller: notes, decoration: const InputDecoration(labelText: "ملاحظات (اختياري)")),
        const SizedBox(height: 12),
        const TextField(decoration: InputDecoration(labelText: "طريقة الدفع", hintText: "الدفع عند الاستلام"), enabled: false),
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

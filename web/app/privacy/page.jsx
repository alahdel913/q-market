export const metadata = { title: 'سياسة الخصوصية - Q Market' };

export default function PrivacyPage() {
  return (
    <main dir="rtl" style={{ maxWidth: 720, margin: '0 auto', padding: '40px 20px', fontFamily: 'Cairo, sans-serif', color: '#1a1a1a', lineHeight: 1.9 }}>
      <h1 style={{ color: '#0B3D2E' }}>سياسة الخصوصية</h1>
      <p>تطبيق وموقع <strong>Q Market</strong> (كيو ماركت) يحترم خصوصيتك. توضح هذه الصفحة ما نجمعه من بيانات وكيف نستخدمها.</p>
      <h2 style={{ color: '#0B3D2E' }}>البيانات التي نجمعها</h2>
      <ul>
        <li>عند تسجيل الدخول بحساب Google: اسمك وبريدك الإلكتروني كما يقدمهما حساب Google لإنشاء حسابك لدينا.</li>
        <li>رقم هاتفك لإتمام الطلبات والتوصيل.</li>
        <li>عنوان التوصيل وتفاصيل الطلبات التي تقوم بها.</li>
      </ul>
      <h2 style={{ color: '#0B3D2E' }}>كيف نستخدم بياناتك</h2>
      <ul>
        <li>إنشاء حسابك وتسجيل دخولك.</li>
        <li>تنفيذ الطلبات والتوصيل والتواصل بشأنها.</li>
      </ul>
      <h2 style={{ color: '#0B3D2E' }}>مشاركة البيانات</h2>
      <p>لا نبيع بياناتك ولا نشاركها مع أطراف ثالثة لأغراض تسويقية.</p>
      <h2 style={{ color: '#0B3D2E' }}>التواصل</h2>
      <p>لأي استفسار حول الخصوصية يمكنك مراسلتنا عبر بريد الدعم المسجل في شاشة تسجيل الدخول.</p>
    </main>
  );
}

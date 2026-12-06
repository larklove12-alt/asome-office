/*!
 * 어썸오피스 ERP — 홈택스 전자세금계산서(일반) 일괄발급 업로드용 .xls 생성기
 * ------------------------------------------------------------------
 * 국세청 홈택스 '전자(세금)계산서 일괄발급' 양식과 같은 구조로 만든다.
 *   - 첫 시트 이름 : 엑셀업로드양식
 *   - 1행 제목 / 2~4행 안내 / 5행 항목명 / 6행 비움 / 7행부터 데이터
 *   - A ~ BG 59칸 고정, 한 줄 = 세금계산서 1장, 품목은 한 장에 4개까지
 *   - 반드시 Excel 97-2003 BIFF8(.xls) 바이너리로 쓴다. (HTML 표를 .xls로 저장하면 홈택스가 거부)
 *
 * awesome-office/hometax-invoice/generate_hometax_excel.py 의 규격을 그대로 옮겼다.
 * 브라우저에서는 window.ASOME_HOMETAX, 테스트에서는 module.exports 로 쓴다.
 */
(function (root, factory) {
  'use strict';
  var api = factory();
  if (typeof module === 'object' && module.exports) module.exports = api;
  else root.ASOME_HOMETAX = api;
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var COL_COUNT = 59;
  var HEADER_ROW = 5;        // 1-based: 항목명 행
  var DATA_START_ROW = 7;    // 1-based: 첫 데이터 행
  var SHEET_UPLOAD = '엑셀업로드양식';
  var SHEET_DESC = '항목설명';
  var ITEMS_PER_INVOICE = 4; // 홈택스 일괄양식의 품목 한도
  var MAX_ROWS = 100;        // 홈택스 업로드 1회 최대 100건

  var COLUMNS = [
    '전자(세금)계산서 종류 (01:일반, 02:영세율)',   // A  0
    '작성일자',                                     // B  1
    '공급자 등록번호 ("-" 없이 입력)',               // C  2
    '공급자 종사업장번호',                           // D  3
    '공급자 상호',                                   // E  4
    '공급자 성명',                                   // F  5
    '공급자 사업장주소',                             // G  6
    '공급자 업태',                                   // H  7
    '공급자 종목',                                   // I  8
    '공급자 이메일',                                 // J  9
    '공급받는자 등록번호 ("-" 없이 입력)',           // K 10
    '공급받는자 종사업장번호',                       // L 11
    '공급받는자 상호',                               // M 12
    '공급받는자 성명',                               // N 13
    '공급받는자 사업장주소',                         // O 14
    '공급받는자 업태',                               // P 15
    '공급받는자 종목',                               // Q 16
    '공급받는자 이메일1',                            // R 17
    '공급받는자 이메일2',                            // S 18
    '공급가액',                                      // T 19
    '세액',                                          // U 20
    '비고',                                          // V 21
  ];
  for (var _i = 1; _i <= ITEMS_PER_INVOICE; _i++) {
    COLUMNS.push(
      '일자' + _i + ' (2자리, 작성년월 제외)',
      '품목' + _i,
      '규격' + _i,
      '수량' + _i,
      '단가' + _i,
      '공급가액' + _i,
      '세액' + _i,
      '품목비고' + _i
    );
  }
  COLUMNS.push('현금', '수표', '어음', '외상미수금', '영수(01), 청구(02)');

  var IDX = {
    type: 0, date: 1,
    sup_biz: 2, sup_sub: 3, sup_name: 4, sup_ceo: 5,
    sup_addr: 6, sup_type: 7, sup_item: 8, sup_email: 9,
    buy_biz: 10, buy_sub: 11, buy_name: 12, buy_ceo: 13,
    buy_addr: 14, buy_type: 15, buy_item: 16,
    buy_email1: 17, buy_email2: 18,
    supply: 19, tax: 20, remark: 21
  };
  var ITEM_BASE = 22;
  var ITEM_OFF = { day: 0, name: 1, spec: 2, qty: 3, price: 4, supply: 5, tax: 6, memo: 7 };

  var NOTICE_TITLE = '엑셀 업로드 양식(전자세금계산서-일반)';
  var NOTICES = [
    '★ 실제 업로드할 DATA는 7행부터 입력하여야 합니다. 최대 100건까지 입력이 가능하며, ' +
      '발급은 한 번의 전자서명으로 50건까지 처리됩니다.',
    '★ 임의로 행을 추가하거나 삭제하면 파일을 제대로 읽지 못할 수 있습니다. 양식 안에서만 작성하십시오.',
    '★ 전자(세금)계산서 종류는 반드시 해당 코드(01:일반, 02:영세율)를 입력하고, 품목은 1건 이상 ' +
      '입력하십시오. 사업자등록번호는 \'-\' 없이 숫자만 입력합니다.'
  ];

  var DESC_ROWS = [
    ['전자(세금)계산서 종류', '01 = 일반과세, 02 = 영세율', '어썸오피스는 01 고정'],
    ['작성일자', 'YYYYMMDD 8자리 (예: 20261130)', '출고일 또는 그 달 말일'],
    ['공급자 등록번호', '숫자 10자리, \'-\' 없이', 'ERP [설정] 공급자 사업자등록번호'],
    ['공급자 종사업장번호', '종사업장이 있을 때만', '비워 둠'],
    ['공급자 상호 / 성명', '상호와 대표자명', 'ERP [설정]'],
    ['공급자 사업장주소', '사업자등록증 주소', 'ERP [설정]'],
    ['공급자 업태 / 종목', '사업자등록증의 업태·종목', 'ERP [설정] (비어 있으면 빈 칸)'],
    ['공급자 이메일', '세금계산서 관련 메일 주소', 'ERP [설정]'],
    ['공급받는자 등록번호', '숫자 10자리, \'-\' 없이', 'ERP [거래처]'],
    ['공급받는자 상호 / 성명', '거래처명 / 대표자명', 'ERP [거래처]'],
    ['공급받는자 사업장주소', '거래처 주소', 'ERP [거래처]'],
    ['공급받는자 업태 / 종목', '거래처 업태·종목', 'ERP [거래처] (비어 있으면 빈 칸)'],
    ['공급받는자 이메일1·2', '전자세금계산서 받을 메일', 'ERP [거래처]'],
    ['공급가액 / 세액', '품목 공급가액·세액의 합계', '자동 계산'],
    ['비고', '예: 2026년 12월분', '월 표기 + 출고 비고'],
    ['일자1~4', '작성년월을 뺀 2자리 (예: 31)', '비워 두면 작성일자를 따름'],
    ['품목1~4', '품목명', '출고 품목 / 복합기 월 임대료'],
    ['규격1~4', '규격(모델명 등)', '출고 품목 규격'],
    ['수량1~4 / 단가1~4', '수량 × 단가 = 공급가액', '자동 계산'],
    ['품목별 공급가액·세액', '품목별 금액과 10% 세액', '자동 계산 (원 단위 절사)'],
    ['현금 / 수표 / 어음 / 외상미수금', '결제 수단별 금액', '비워 둠'],
    ['영수(01) / 청구(02)', '01 = 영수, 02 = 청구', '다운로드 화면에서 선택 (기본 청구)']
  ];

  /* ---------------------------------------------------------------- helpers */

  function text(v) {
    if (v === null || v === undefined) return '';
    return String(v).trim();
  }

  function digitsOnly(v) {
    return text(v).replace(/[^0-9]/g, '');
  }

  function toInt(v, fallback) {
    if (v === null || v === undefined || v === '') return fallback || 0;
    if (typeof v === 'number') return Number.isFinite(v) ? Math.round(v) : (fallback || 0);
    var s = String(v).replace(/,/g, '').replace(/원/g, '').trim();
    if (!s) return fallback || 0;
    var n = Number(s);
    return Number.isFinite(n) ? Math.round(n) : (fallback || 0);
  }

  function vatOf(supply, rate) {
    var r = (rate === undefined || rate === null) ? 0.1 : rate;
    return Math.floor(Math.max(0, Math.round(supply)) * r);
  }

  function pad2(n) { return (n < 10 ? '0' : '') + n; }

  function yyyymmdd(d) {
    if (!d) return '';
    var s = String(d).replace(/[^0-9]/g, '');
    return s.length >= 8 ? s.slice(0, 8) : s;
  }

  function ymd(dateObj) {
    return '' + dateObj.getFullYear() + pad2(dateObj.getMonth() + 1) + pad2(dateObj.getDate());
  }

  function monthLastDay(month) {
    var m = String(month || '').match(/^(\d{4})-(\d{1,2})$/);
    if (!m) return '';
    var y = Number(m[1]), mo = Number(m[2]);
    var last = new Date(y, mo, 0).getDate();
    return '' + y + pad2(mo) + pad2(last);
  }

  function remarkFor(dateStr, month, memo) {
    var mm = String(month || '').match(/^(\d{4})-(\d{1,2})$/);
    var base;
    if (mm) base = mm[1] + '년 ' + Number(mm[2]) + '월분';
    else if (dateStr && dateStr.length >= 6) base = dateStr.slice(0, 4) + '년 ' + Number(dateStr.slice(4, 6)) + '월분';
    else base = '';
    var extra = text(memo);
    if (extra) base = base ? base + ' / ' + extra : extra;
    return base;
  }

  /* ------------------------------------------------------------ model → row */

  /**
   * 한 장(59칸)의 값 배열.
   * model = {
   *   date: '20261231',                     // 작성일자 YYYYMMDD
   *   client: {name, bizno, ceo, address, email, email2, uptae, jongmok},
   *   items: [{name, spec, qty, price, supply, tax}],
   *   supply, tax,                          // 총 공급가액·세액 (없으면 품목 합계)
   *   remark,                               // 비고
   *   typeCode                              // '01' | '02' (없으면 인자 사용)
   * }
   */
  function invoiceRow(model, supplier, typeCode) {
    supplier = supplier || {};
    var client = (model && model.client) || {};
    var items = (model && model.items) || [];
    var row = new Array(COL_COUNT);
    for (var k = 0; k < COL_COUNT; k++) row[k] = '';

    var supplySum = 0, taxSum = 0, i;
    for (i = 0; i < items.length; i++) {
      supplySum += toInt(items[i].supply, 0);
      taxSum += toInt(items[i].tax, 0);
    }
    var supply = (model && model.supply !== undefined && model.supply !== null) ? toInt(model.supply, 0) : supplySum;
    var tax = (model && model.tax !== undefined && model.tax !== null) ? toInt(model.tax, 0) : taxSum;

    row[IDX.type] = '01';                                        // 일반과세
    row[IDX.date] = yyyymmdd(model && model.date);
    row[IDX.sup_biz] = digitsOnly(supplier.bizno);
    row[IDX.sup_sub] = digitsOnly(supplier.sub_bizno);
    row[IDX.sup_name] = text(supplier.name);
    row[IDX.sup_ceo] = text(supplier.ceo);
    row[IDX.sup_addr] = text(supplier.address);
    row[IDX.sup_type] = text(supplier.uptae);
    row[IDX.sup_item] = text(supplier.jongmok);
    row[IDX.sup_email] = text(supplier.email);

    row[IDX.buy_biz] = digitsOnly(client.bizno);
    row[IDX.buy_sub] = '';
    row[IDX.buy_name] = text(client.name);
    row[IDX.buy_ceo] = text(client.ceo);
    row[IDX.buy_addr] = text(client.address);
    row[IDX.buy_type] = text(client.uptae);
    row[IDX.buy_item] = text(client.jongmok);
    row[IDX.buy_email1] = text(client.email);
    row[IDX.buy_email2] = text(client.email2);

    row[IDX.supply] = supply;
    row[IDX.tax] = tax;
    row[IDX.remark] = text(model && model.remark);

    for (i = 0; i < items.length && i < ITEMS_PER_INVOICE; i++) {
      var it = items[i];
      var b = ITEM_BASE + 8 * i;
      row[b + ITEM_OFF.day] = text(it.day);
      row[b + ITEM_OFF.name] = text(it.name);
      row[b + ITEM_OFF.spec] = text(it.spec);
      row[b + ITEM_OFF.qty] = toInt(it.qty, 0);
      row[b + ITEM_OFF.price] = toInt(it.price, 0);
      row[b + ITEM_OFF.supply] = toInt(it.supply, 0);
      row[b + ITEM_OFF.tax] = toInt(it.tax, 0);
      row[b + ITEM_OFF.memo] = text(it.memo);
    }

    row[54] = '';  // 현금
    row[55] = '';  // 수표
    row[56] = '';  // 어음
    row[57] = '';  // 외상미수금
    row[58] = text((model && model.typeCode) || typeCode || '02');
    return row;
  }

  /** 항목명·안내문까지 포함한 시트 값(행 배열). */
  function sheetRows(models, supplier, typeCode) {
    var out = [
      [NOTICE_TITLE],
      [NOTICES[0]],
      [NOTICES[1]],
      [NOTICES[2]],
      COLUMNS.slice(),
      new Array(COL_COUNT).fill('')
    ];
    (models || []).forEach(function (m) { out.push(invoiceRow(m, supplier, typeCode)); });
    return out;
  }

  /* ------------------------------------------------------------ workbook IO */

  function applyLayout(ws, XLSX) {
    var merges = [];
    for (var r = 0; r < 4; r++) merges.push({ s: { r: r, c: 0 }, e: { r: r, c: COL_COUNT - 1 } });
    ws['!merges'] = merges;

    var widths = { 0: 12, 1: 11, 2: 13, 4: 14, 5: 10, 6: 34, 7: 12, 8: 14, 9: 24,
      10: 14, 12: 22, 13: 10, 14: 34, 15: 12, 16: 14, 17: 24, 18: 24,
      19: 12, 20: 11, 21: 18, 58: 10 };
    var cols = [];
    for (var c = 0; c < COL_COUNT; c++) cols.push({ wch: widths[c] || 12 });
    for (var n = 0; n < ITEMS_PER_INVOICE; n++) {
      var b = ITEM_BASE + 8 * n;
      cols[b] = { wch: 6 };
      cols[b + 1] = { wch: 24 };
      cols[b + 2] = { wch: 8 };
      cols[b + 3] = { wch: 8 };
      cols[b + 4] = { wch: 10 };
      cols[b + 5] = { wch: 12 };
      cols[b + 6] = { wch: 10 };
    }
    ws['!cols'] = cols;
    return ws;
  }

  function buildWorkbook(models, supplier, typeCode, XLSX) {
    var aoa = sheetRows(models, supplier, typeCode);
    var ws = XLSX.utils.aoa_to_sheet(aoa);
    ws['!ref'] = XLSX.utils.encode_range({ s: { r: 0, c: 0 }, e: { r: aoa.length - 1, c: COL_COUNT - 1 } });
    applyLayout(ws, XLSX);

    var wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, SHEET_UPLOAD);

    var desc = [['항목', '작성 규칙', '어썸오피스 기본값']].concat(DESC_ROWS);
    var ds = XLSX.utils.aoa_to_sheet(desc);
    ds['!cols'] = [{ wch: 28 }, { wch: 46 }, { wch: 40 }];
    XLSX.utils.book_append_sheet(wb, ds, SHEET_DESC);
    return wb;
  }

  /** 실제 홈택스 업로드용 BIFF8(.xls) 바이트. */
  function writeXls(models, supplier, typeCode, XLSX) {
    var wb = buildWorkbook(models, supplier, typeCode, XLSX);
    return XLSX.write(wb, { bookType: 'biff8', type: 'array', compression: false });
  }

  function chunk(list, size) {
    var out = [], i;
    for (i = 0; i < list.length; i += size) out.push(list.slice(i, i + size));
    return out;
  }

  function fileName(month, typeCode, count, part, parts) {
    var m = String(month || '').replace(/[^0-9]/g, '');
    var t = String(typeCode || '02');
    return 'hometax_' + m + '_' + t + '_' + count + 'ea' + (parts > 1 ? '_' + part + 'of' + parts : '') + '.xls';
  }

  return {
    COL_COUNT: COL_COUNT,
    HEADER_ROW: HEADER_ROW,
    DATA_START_ROW: DATA_START_ROW,
    SHEET_UPLOAD: SHEET_UPLOAD,
    SHEET_DESC: SHEET_DESC,
    ITEMS_PER_INVOICE: ITEMS_PER_INVOICE,
    MAX_ROWS: MAX_ROWS,
    COLUMNS: COLUMNS,
    IDX: IDX,
    ITEM_BASE: ITEM_BASE,
    ITEM_OFF: ITEM_OFF,
    NOTICES: NOTICES,
    NOTICE_TITLE: NOTICE_TITLE,
    text: text,
    digitsOnly: digitsOnly,
    toInt: toInt,
    vatOf: vatOf,
    yyyymmdd: yyyymmdd,
    ymd: ymd,
    monthLastDay: monthLastDay,
    remarkFor: remarkFor,
    invoiceRow: invoiceRow,
    sheetRows: sheetRows,
    buildWorkbook: buildWorkbook,
    writeXls: writeXls,
    chunk: chunk,
    fileName: fileName
  };
});

angular.module('school')
    .controller('Reports', ['$http', '$filter', function ($http, $filter) {
        var rp = this, now = new Date();
        rp.now = now;
        rp.from = new Date(now.getFullYear(), now.getMonth(), 1);
        rp.to = now;
        rp.year = '2026-2027'; rp.term = 'HK1';

        function day(d) { return $filter('date')(d, 'yyyy-MM-dd'); }
        function fail() { rp.msg = 'Không tải được dữ liệu'; }
        function get(url, params) {
            return $http.get(url, { params: params }).then(function (r) { return r.data; });
        }

        function summary() {
            get('/api/statistics/dashboard').then(function (d) { rp.sum = d; }, fail);
            get('/api/leaves').then(function (d) {
                rp.pending = d.filter(function (l) { return l.status === 0; });
            }, fail);
            get('/api/classes', { size: 100 }).then(function (d) {
                rp.chart = d.items.map(function (c) {
                    var bar = { name: c.name, total: c.studentCount, present: 0, excused: 0, absent: 0 };
                    get('/api/statistics/attendance', { classId: c.id, from: day(now), to: day(now) })
                        .then(function (rows) {
                            rows.forEach(function (s) {
                                ['present', 'excused', 'absent'].forEach(function (k) {
                                    bar[k] += s[k] * 100 / (rows.length || 1);
                                });
                            });
                        }, fail);
                    return bar;
                });
            }, fail);
        }

        function decide(l, action, body) {
            $http.put('/api/leaves/' + l.id + '/' + action, body).then(summary, fail);
        }
        rp.approve = function (l) { decide(l, 'approve'); };
        rp.reject = function (l) {
            var reason = prompt('Lý do từ chối');
            if (reason) decide(l, 'reject', { reason: reason });
        };

        rp.load = function () {
            if (!rp.classId || !rp.from || !rp.to) return;
            rp.msg = '';
            get('/api/statistics/attendance', { classId: rp.classId, from: day(rp.from), to: day(rp.to) })
                .then(function (d) { rp.rows = d; }, fail);
            get('/api/statistics/results', { classId: rp.classId, schoolYear: rp.year, term: rp.term })
                .then(function (d) { rp.results = d; }, fail);
        };

        get('/api/messages/contacts').then(function (d) {
            rp.unread = d.reduce(function (n, c) { return n + c.unread; }, 0);
        }, fail);
        get('/api/notifications').then(function (d) {
            rp.notices = d.filter(function (n) { return !n.isRead; }).length;
        }, fail);
        summary();
    }]);
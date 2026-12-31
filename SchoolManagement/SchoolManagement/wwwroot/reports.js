angular.module('school')
    .controller('Reports', ['$http', '$filter', function ($http, $filter) {
        var rp = this, now = new Date();
        rp.from = new Date(now.getFullYear(), now.getMonth(), 1);
        rp.to = now;
        rp.year = '2026-2027'; rp.term = 'HK1';

        function day(d) { return $filter('date')(d, 'yyyy-MM-dd'); }
        function fail() { rp.msg = 'Không tải được báo cáo, hãy kiểm tra lớp và khoảng ngày'; }

        rp.load = function () {
            if (!rp.classId || !rp.from || !rp.to) return;
            rp.msg = ''; rp.rows = []; rp.results = null;
            $http.get('/api/statistics/attendance',
                { params: { classId: rp.classId, from: day(rp.from), to: day(rp.to) } })
                .then(function (r) { rp.rows = r.data; }, fail);
            $http.get('/api/statistics/results',
                { params: { classId: rp.classId, schoolYear: rp.year, term: rp.term } })
                .then(function (r) { rp.results = r.data; }, fail);
        };

        $http.get('/api/statistics/dashboard').then(function (r) { rp.sum = r.data; }, fail);
    }]);
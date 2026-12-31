angular.module('school')
    .controller('Files', ['$http', '$scope', function ($http, $scope) {
        var fc = this;
        fc.year = '2026-2027'; fc.term = 'HK1';

        function fail() { fc.msg = 'Không thực hiện được'; }

        function download(url, params, name) {
            $http.get(url, { params: params, responseType: 'blob' }).then(function (r) {
                var a = document.createElement('a');
                a.href = URL.createObjectURL(r.data);
                a.download = name;
                a.click();
                setTimeout(function () { URL.revokeObjectURL(a.href); }, 1000);
            }, fail);
        }

        fc.export = function (format) {
            download('/api/files/students', { format: format }, 'hocsinh.' + format);
        };
        fc.pdf = function () {
            download('/api/files/report-card/' + fc.studentId,
                { schoolYear: fc.year, term: fc.term }, 'phieudiem.pdf');
        };
        fc.upload = function () {
            var file = document.getElementById('importFile').files[0];
            if (!file) { fc.msg = 'Hãy chọn file'; return; }
            var data = new FormData();
            data.append('file', file);
            $http.post('/api/files/students/import', data,
                { headers: { 'Content-Type': undefined }, transformRequest: angular.identity })
                .then(function (r) {
                    fc.errors = r.data.errors;
                    fc.msg = 'Đã nhập ' + r.data.imported + ' học sinh';
                    $scope.vm.search();
                }, fail);
        };

        $http.get('/api/students', { params: { size: 100 } })
            .then(function (r) { fc.students = r.data.items; }, fail);
    }]);

document.addEventListener("DOMContentLoaded", function () {

    // =====================================================
    // 1. KHAI BÁO CÁC PHẦN TỬ HTML
    // =====================================================

    const tableBody = document.getElementById("studentTableBody");
    const studentModalElement = document.getElementById("studentModal");

    const studentForm = document.getElementById("studentForm");
    const btnAdd = document.getElementById("btnAdd");
    const btnSave = document.getElementById("btnSave");
    const alertMessage = document.getElementById("alertMessage");

    const searchKeyword = document.getElementById("searchKeyword");
    const pageSizeSelect = document.getElementById("pageSize");
    const paginationContainer = document.getElementById("paginationContainer");
    const paginationInfo = document.getElementById("paginationInfo");
    const btnResetSearch = document.getElementById("btnResetSearch");

    // Kiểm tra Bootstrap Modal
    if (!studentModalElement || typeof bootstrap === "undefined") {
        console.error("Không tìm thấy Bootstrap hoặc Student Modal.");
        return;
    }

    const studentModal = new bootstrap.Modal(studentModalElement);

    // Kiểm tra CSRF Token
    const tokenElement = document.querySelector(
        '#antiForgeryForm input[name="__RequestVerificationToken"]'
    );

    if (!tokenElement) {
        console.error("Không tìm thấy CSRF Token.");
        return;
    }

    const token = tokenElement.value;

    // =====================================================
    // 2. KHAI BÁO BIẾN
    // =====================================================

    let isEdit = false;

    let currentPage = 1;
    let pageSize = 5;
    let currentKeyword = "";

    let searchTimer = null;

    // Kiểm soát các yêu cầu tải danh sách
    let latestLoadRequest = 0;

    // =====================================================
    // 3. KHAI BÁO ĐƯỜNG DẪN API
    // =====================================================

    const urls = {
        getStudents: "/Student/GetStudents",
        getFaculties: "/Student/GetFaculties",
        create: "/Student/CreateAjax",
        edit: "/Student/EditAjax",
        delete: "/Student/DeleteAjax"
    };

    // =====================================================
    // 4. HIỂN THỊ THÔNG BÁO
    // =====================================================

    function showMessage(message, type = "success") {

        if (!alertMessage) return;

        alertMessage.innerHTML = "";

        const alert = document.createElement("div");

        alert.className =
            `alert alert-${type} alert-dismissible fade show`;

        const content = document.createElement("span");
        content.textContent = message;

        const closeButton = document.createElement("button");

        closeButton.type = "button";
        closeButton.className = "btn-close";
        closeButton.setAttribute("data-bs-dismiss", "alert");

        alert.appendChild(content);
        alert.appendChild(closeButton);

        alertMessage.appendChild(alert);
    }

    // =====================================================
    // 5. GỬI YÊU CẦU AJAX
    // =====================================================

    async function sendRequest(url, data = null) {

        const options = {
            method: data ? "POST" : "GET",
            headers: {}
        };

        if (data) {

            data.set("__RequestVerificationToken", token);

            options.headers["Content-Type"] =
                "application/x-www-form-urlencoded; charset=UTF-8";

            options.headers["RequestVerificationToken"] = token;

            options.body = new URLSearchParams(data).toString();
        }

        const response = await fetch(url, options);

        let result;

        try {
            result = await response.json();
        }
        catch {
            throw new Error("Máy chủ trả về dữ liệu không hợp lệ.");
        }

        if (!response.ok) {

            throw new Error(
                result.message || "Có lỗi xảy ra khi xử lý yêu cầu."
            );
        }

        return result;
    }

    // =====================================================
    // 6. TẢI DANH SÁCH SINH VIÊN
    // =====================================================

    async function loadStudents() {

        const requestId = ++latestLoadRequest;

        try {

            tableBody.innerHTML = `
                <tr>
                    <td colspan="5" class="text-center">
                        Đang tải dữ liệu...
                    </td>
                </tr>
            `;

            const params = new URLSearchParams({
                page: currentPage,
                pageSize: pageSize,
                keyword: currentKeyword
            });

            const result = await sendRequest(
                `${urls.getStudents}?${params.toString()}`
            );

            // Không sử dụng kết quả của yêu cầu cũ
            if (requestId !== latestLoadRequest) {
                return;
            }

            if (!result.success) {
                throw new Error(
                    result.message || "Không thể tải danh sách sinh viên."
                );
            }

            const students = result.data || [];
            const pagination = result.pagination;

            if (!pagination) {
                throw new Error("Dữ liệu phân trang không hợp lệ.");
            }

            // Cập nhật trạng thái phân trang
            currentPage = pagination.currentPage;

            // Xóa dữ liệu cũ
            tableBody.innerHTML = "";

            // Không có sinh viên
            if (students.length === 0) {

                tableBody.innerHTML = `
                    <tr>
                        <td colspan="5" class="text-center text-muted">
                            Không tìm thấy sinh viên.
                        </td>
                    </tr>
                `;

            }
            else {

                students.forEach((student, index) => {

                    const row = document.createElement("tr");

                    const values = [
                        (currentPage - 1) * pageSize + index + 1,
                        student.studentCode,
                        student.fullName,
                        student.facultyName
                    ];

                    values.forEach(value => {

                        const cell = document.createElement("td");

                        cell.textContent = value ?? "";

                        row.appendChild(cell);

                    });

                    // Nút sửa
                    const actionCell = document.createElement("td");

                    const editButton = document.createElement("button");

                    editButton.type = "button";
                    editButton.className =
                        "btn btn-warning btn-sm me-1";
                    editButton.textContent = "Sửa";

                    editButton.addEventListener("click", function () {
                        openEditModal(student);
                    });

                    // Nút xóa
                    const deleteButton = document.createElement("button");

                    deleteButton.type = "button";
                    deleteButton.className = "btn btn-danger btn-sm";
                    deleteButton.textContent = "Xóa";

                    deleteButton.addEventListener("click", function () {
                        deleteStudent(student.studentCode);
                    });

                    actionCell.appendChild(editButton);
                    actionCell.appendChild(deleteButton);

                    row.appendChild(actionCell);

                    tableBody.appendChild(row);

                });

            }

            // Hiển thị phân trang
            renderPagination(pagination);

        }
        catch (error) {

            // Chỉ hiển thị lỗi của yêu cầu mới nhất
            if (requestId !== latestLoadRequest) {
                return;
            }

            console.error("Lỗi tải danh sách sinh viên:", error);

            tableBody.innerHTML = `
                <tr>
                    <td colspan="5" class="text-center text-danger">
                        Không thể tải danh sách sinh viên.
                    </td>
                </tr>
            `;

            paginationInfo.textContent = "";
            paginationContainer.innerHTML = "";

            showMessage(error.message, "danger");

        }
    }

    // =====================================================
    // 7. HIỂN THỊ PHÂN TRANG
    // =====================================================

    function renderPagination(pagination) {

        const totalItems = pagination.totalItems;
        const totalPages = pagination.totalPages;
        const page = pagination.currentPage;

        paginationInfo.textContent =
            `Trang ${page}/${totalPages} - Tổng ${totalItems} sinh viên`;

        paginationContainer.innerHTML = "";

        // Trang trước
        addPageButton(
            "«",
            page - 1,
            page === 1,
            false
        );

        // Các trang
        for (let i = 1; i <= totalPages; i++) {

            addPageButton(
                i,
                i,
                false,
                i === page
            );

        }

        // Trang sau
        addPageButton(
            "»",
            page + 1,
            page === totalPages,
            false
        );

    }

    // =====================================================
    // 8. TẠO NÚT PHÂN TRANG
    // =====================================================

    function addPageButton(text, page, disabled = false, active = false) {

        const li = document.createElement("li");

        li.className = "page-item";

        if (disabled) {
            li.classList.add("disabled");
        }

        if (active) {
            li.classList.add("active");
        }

        const button = document.createElement("button");

        button.type = "button";
        button.className = "page-link";
        button.textContent = text;

        button.disabled = disabled || active;

        button.addEventListener("click", function () {

            if (disabled || active) return;

            currentPage = page;

            loadStudents();

        });

        li.appendChild(button);

        paginationContainer.appendChild(li);

    }

    // =====================================================
    // 9. TÌM KIẾM SINH VIÊN
    // =====================================================

    searchKeyword.addEventListener("input", function () {

        clearTimeout(searchTimer);

        searchTimer = setTimeout(function () {

            // Lấy từ khóa mới nhất
            currentKeyword = searchKeyword.value.trim();

            // Khi tìm kiếm luôn bắt đầu từ trang 1
            currentPage = 1;

            // Tải lại danh sách theo từ khóa
            loadStudents();

        }, 400);

    });

    // =====================================================
    // 10. THAY ĐỔI SỐ SINH VIÊN MỖI TRANG
    // =====================================================

    pageSizeSelect.addEventListener("change", function () {

        clearTimeout(searchTimer);

        pageSize = parseInt(pageSizeSelect.value, 10);

        currentKeyword = searchKeyword.value.trim();

        currentPage = 1;

        loadStudents();

    });

    // =====================================================
    // 11. XÓA TỪ KHÓA VÀ TẢI LẠI TOÀN BỘ DANH SÁCH
    // =====================================================

    btnResetSearch.addEventListener("click", function () {

        clearTimeout(searchTimer);

        // Xóa ô tìm kiếm
        searchKeyword.value = "";

        // Xóa từ khóa đang lưu
        currentKeyword = "";

        // Quay lại trang đầu tiên
        currentPage = 1;

        // Tải lại toàn bộ danh sách
        loadStudents();

    });

    // =====================================================
    // 12. TẢI DANH SÁCH KHOA
    // =====================================================

    async function loadFaculties(selectedFaculty = "") {

        const select = document.getElementById("FacultyId");

        select.innerHTML = `
            <option value="">-- Chọn khoa --</option>
        `;

        const result = await sendRequest(urls.getFaculties);

        if (!result.success) {
            throw new Error("Không thể tải danh sách khoa.");
        }

        result.data.forEach(faculty => {

            const option = document.createElement("option");

            option.value = faculty.facultyId;
            option.textContent = faculty.facultyName;

            select.appendChild(option);

        });

        select.value = selectedFaculty;

    }

    // =====================================================
    // 13. XÓA LỖI VALIDATION
    // =====================================================

    function clearErrors() {

        document.getElementById("FullNameError").textContent = "";

        document.getElementById("FacultyIdError").textContent = "";

    }

    // =====================================================
    // 14. MỞ MODAL THÊM SINH VIÊN
    // =====================================================

    btnAdd.addEventListener("click", async function () {

        isEdit = false;

        studentForm.reset();

        clearErrors();

        document.getElementById("StudentCode").value = "";

        document.getElementById("studentModalLabel").textContent =
            "Thêm sinh viên";

        document.getElementById("studentCodeInfo").textContent =
            "Mã sinh viên sẽ được hệ thống tự động tạo.";

        btnSave.disabled = false;
        btnSave.textContent = "Thêm sinh viên";

        try {

            await loadFaculties();

            studentModal.show();

        }
        catch (error) {

            showMessage(error.message, "danger");

        }

    });

    // =====================================================
    // 15. MỞ MODAL SỬA SINH VIÊN
    // =====================================================

    async function openEditModal(student) {

        isEdit = true;

        studentForm.reset();

        clearErrors();

        document.getElementById("StudentCode").value =
            student.studentCode;

        document.getElementById("FullName").value =
            student.fullName;

        document.getElementById("studentModalLabel").textContent =
            "Sửa thông tin sinh viên";

        document.getElementById("studentCodeInfo").textContent =
            "Mã sinh viên: " + student.studentCode;

        btnSave.disabled = false;
        btnSave.textContent = "Lưu thay đổi";

        try {

            await loadFaculties(student.facultyId);

            studentModal.show();

        }
        catch (error) {

            showMessage(error.message, "danger");

        }

    }

    // =====================================================
    // 16. LƯU SINH VIÊN - THÊM HOẶC SỬA
    // =====================================================

    btnSave.addEventListener("click", async function () {

        clearErrors();

        const fullName =
            document.getElementById("FullName").value.trim();

        const facultyId =
            document.getElementById("FacultyId").value;

        if (!fullName) {

            document.getElementById("FullNameError").textContent =
                "Họ và tên không được để trống.";

            return;

        }

        if (!facultyId) {

            document.getElementById("FacultyIdError").textContent =
                "Vui lòng chọn khoa.";

            return;

        }

        const formData = new URLSearchParams();

        formData.append("FullName", fullName);

        formData.append("FacultyId", facultyId);

        let url;

        if (isEdit) {

            formData.append(
                "StudentCode",
                document.getElementById("StudentCode").value
            );

            url = urls.edit;

        }
        else {

            url = urls.create;

        }

        try {

            btnSave.disabled = true;

            btnSave.textContent = "Đang lưu...";

            const result = await sendRequest(url, formData);

            if (!result.success) {
                throw new Error(
                    result.message || "Không thể lưu sinh viên."
                );
            }

            studentModal.hide();

            showMessage(result.message, "success");

            // Thêm mới: quay về trang đầu
            if (!isEdit) {
                currentPage = 1;
            }

            await loadStudents();

        }
        catch (error) {

            showMessage(error.message, "danger");

        }
        finally {

            btnSave.disabled = false;

            btnSave.textContent = isEdit
                ? "Lưu thay đổi"
                : "Thêm sinh viên";

        }

    });

    // =====================================================
    // 17. XÓA SINH VIÊN
    // =====================================================

    async function deleteStudent(studentCode) {

        const confirmed = confirm(
            "Bạn có chắc chắn muốn xóa sinh viên " +
            studentCode + " không?"
        );

        if (!confirmed) return;

        const formData = new URLSearchParams();

        formData.append("id", studentCode);

        try {

            const result = await sendRequest(
                urls.delete,
                formData
            );

            if (!result.success) {
                throw new Error(
                    result.message || "Không thể xóa sinh viên."
                );
            }

            showMessage(result.message, "success");

            // Tải lại danh sách sau khi xóa
            // Controller sẽ tự điều chỉnh trang nếu cần
            await loadStudents();

        }
        catch (error) {

            showMessage(error.message, "danger");

        }

    }

    // =====================================================
    // 18. KHỞI TẠO
    // =====================================================

    loadStudents();

});
